using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LiteWallpaper
{
    /// <summary>Low-memory wallpaper surface hosted behind desktop icons, with folder rotation.</summary>
    public sealed class WallpaperForm : Form
    {
        private Image _image;
        private VideoGraph _video;
        private VideoGraph _oldVideo;
        private readonly Timer _watchdog;
        private readonly Timer _fadeTimer;
        private bool _fading;
        private int _fadeStep;
        private IntPtr _fadeHwnd;
        private Settings _settings;
        private string[] _playlist = new string[0];
        private int _playlistIndex;
        private int _imageChangedAt;
        private int _failRetryAt;
        private int _consecutiveFailures;
        private double _lastVideoPos;
        private bool _isVideo;
        private bool _paused;
        private IntPtr _workerW;
        private int _tick;

        // Hotkey still-image swap. The filter graph is kept alive and merely paused,
        // so the playback position survives without a reload.
        private bool _desktopImageActive;
        private bool _desktopPausedVideo;
        private Image _desktopImage;
        private string _desktopImagePath;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hwnd, out NativeRect rect);

        private const int GwlExStyle = -20;
        private const int WsExLayered = 0x00080000;
        private const uint LwaAlpha = 0x00000002;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoActivate = 0x0010;
        private const int FadeSteps = 10;
        private const int FadeIntervalMs = 35;   // ~350 ms crossfade

        private delegate bool EnumChildProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, EnumChildProc callback, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hwnd);

        /// <summary>Holds every interface of one DirectShow filter graph.</summary>
        private sealed class VideoGraph
        {
            public object Com;
            public DirectShow.IGraphBuilder Builder;
            public DirectShow.IMediaControl Control;
            public DirectShow.IVideoWindow VideoWindow;
            public DirectShow.IMediaPosition Position;
            public DirectShow.IBasicAudio Audio;

            public static VideoGraph Create(string path, IntPtr owner)
            {
                VideoGraph g = new VideoGraph();
                try
                {
                    g.Com = DirectShow.CreateFilterGraph();
                    g.Builder = (DirectShow.IGraphBuilder)g.Com;
                    g.Control = (DirectShow.IMediaControl)g.Com;
                    g.VideoWindow = (DirectShow.IVideoWindow)g.Com;
                    g.Position = (DirectShow.IMediaPosition)g.Com;
                    g.Audio = (DirectShow.IBasicAudio)g.Com;

                    int hr = g.Builder.RenderFile(path, null);
                    if (!DirectShow.Ok(hr))
                    {
                        string ext = System.IO.Path.GetExtension(path ?? "").ToLowerInvariant();
                        string hint = (ext == ".webm" || ext == ".mkv" || ext == ".flv" ||
                                       ext == ".m2ts" || ext == ".ts" || ext == ".3gp")
                            ? "此格式需要系统级 DirectShow 解码器（如 LAV Filters）"
                            : "文件无法解析或缺少对应的 DirectShow 解码器，可尝试安装 LAV Filters";
                        throw new Exception(hint + " (0x" + hr.ToString("X8") + ")");
                    }
                    hr = g.VideoWindow.put_Owner(owner);
                    if (!DirectShow.Ok(hr)) throw new Exception("put_Owner failed (0x" + hr.ToString("X8") + ")");
                    g.VideoWindow.put_WindowStyle(
                        DirectShow.WsChild | DirectShow.WsVisible | DirectShow.WsClipSiblings);
                    // Build and start hidden: the first decoded frame is ready before we
                    // reveal it, so there is never an empty (black) video window.
                    g.VideoWindow.put_AutoShow(0);
                    g.VideoWindow.put_Visible(0);
                    return g;
                }
                catch
                {
                    g.Dispose();
                    throw;
                }
            }

            public void Dispose()
            {
                if (Control != null) { try { Control.Stop(); } catch { } }
                if (Com != null) { try { Marshal.ReleaseComObject(Com); } catch { } }
                Com = null;
                Builder = null;
                Control = null;
                VideoWindow = null;
                Position = null;
                Audio = null;
            }
        }

        /// <summary>
        /// Real client size in physical pixels. The form is resized through SetWindowPos
        /// (bypassing WinForms bounds), so ClientSize can be stale on scaled displays.
        /// </summary>
        private Size NativeClientSize()
        {
            if (IsHandleCreated)
            {
                NativeRect r;
                if (GetClientRect(Handle, out r))
                {
                    int w = r.Right - r.Left, h = r.Bottom - r.Top;
                    if (w > 0 && h > 0) return new Size(w, h);
                }
            }
            return ClientSize;
        }

        public event Action<string> MediaFailed;
        public event Action<string> MediaChanged;

        public WallpaperForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            SetStyle(ControlStyles.Opaque | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            _watchdog = new Timer();
            _watchdog.Interval = 250;      // finer polling so the crossfade can pre-roll
            _watchdog.Tick += OnWatchdog;
            _watchdog.Start();

            _fadeTimer = new Timer();
            _fadeTimer.Interval = FadeIntervalMs;
            _fadeTimer.Tick += OnFadeTick;

            Load += delegate { AttachToDesktop(true); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        }

        public bool IsVideo { get { return _isVideo && Visible; } }
        public bool IsPaused { get { return _paused; } }
        public string MediaPath { get { return _playlistIndex < _playlist.Length ? _playlist[_playlistIndex] : null; } }
        public int PlaylistCount { get { return _playlist.Length; } }

        public bool SetMedia(string path, Settings settings)
        {
            return SetMedia(path, settings, settings.FolderMode, null);
        }

        /// <summary>
        /// Startup variant: folder mode is supplied explicitly (so the saved Path stays
        /// untouched) and preferredFile may pick the first item of a folder playlist.
        /// </summary>
        public bool SetMedia(string path, Settings settings, bool folderMode, string preferredFile)
        {
            AbandonDesktopImage();
            StopMedia();
            _settings = settings;
            _paused = false;
            _isVideo = false;
            _consecutiveFailures = 0;
            _failRetryAt = 0;
            _playlistIndex = 0;

            if (string.IsNullOrEmpty(path)) return false;

            if (folderMode && Directory.Exists(path))
                _playlist = Settings.GetFolderPlaylist(path);
            else if (File.Exists(path) && Settings.IsSupportedMedia(path))
                _playlist = new string[] { path };
            else
                _playlist = new string[0];

            if (!string.IsNullOrEmpty(preferredFile))
            {
                for (int i = 0; i < _playlist.Length; i++)
                {
                    if (string.Equals(_playlist[i], preferredFile, StringComparison.OrdinalIgnoreCase))
                    {
                        _playlistIndex = i;
                        break;
                    }
                }
            }

            if (_playlist.Length == 0)
            {
                Hide();
                Invalidate();
                return false;
            }

            if (!Visible) Show();
            AttachToDesktop(_workerW == IntPtr.Zero);
            return PlayCurrent();
        }

        private bool PlayCurrent()
        {
            if (_playlistIndex < 0 || _playlistIndex >= _playlist.Length) return false;
            string file = _playlist[_playlistIndex];
            // A manual "next" while the still image is shown must reveal the renderer
            // again, otherwise the cached image keeps covering the new media.
            if (_desktopImageActive) LeaveDesktopImage();
            if (_fading) FinishFade();      // manual "next" during a fade: finish it at once
            _paused = false;
            _lastVideoPos = 0;

            if (Settings.IsImage(file))
            {
                // Decode the new image while the old video window is still on screen,
                // then release the graph without clearing the image -> no black frame.
                bool ok = LoadImage(file);
                StopMedia(false);
                if (ok)
                {
                    _imageChangedAt = Environment.TickCount;
                    _consecutiveFailures = 0;
                    NotifyChanged(file);
                }
                else
                {
                    OnVideoFailure();
                }
                return ok;
            }

            // Build the next graph first and keep the current one alive. Its frozen
            // last frame stays visible until the new video has faded in (Wallpaper
            // Engine style crossfade), so there is no gap between two clips.
            VideoGraph old = _video;
            IntPtr oldHwnd = old != null ? FindChild(IntPtr.Zero) : IntPtr.Zero;
            if (old != null) { try { old.Control.Pause(); } catch { } }

            VideoGraph g = null;
            try
            {
                g = VideoGraph.Create(file, Handle);
                _video = g;
                ApplyVideoLayout();
                ApplyAudioSettings(_settings);
                int hr = g.Control.Run();
                if (!DirectShow.Ok(hr)) throw new Exception("Run failed (0x" + hr.ToString("X8") + ")");
                _isVideo = true;
                if (old == null)
                {
                    g.VideoWindow.put_Visible(-1);   // OATRUE
                    ClearImage();
                }
            }
            catch (Exception ex)
            {
                if (g != null) g.Dispose();
                if (old != null)
                {
                    // Keep the previous clip running instead of flashing a black desktop.
                    _video = old;
                    _isVideo = true;
                    try { old.Control.Run(); } catch { }
                }
                else
                {
                    _video = null;
                    _isVideo = false;
                }
                Action<string> handler = MediaFailed;
                if (handler != null) handler(ex.Message);
                OnVideoFailure();
                return false;
            }

            if (old != null) BeginFade(old, oldHwnd);
            _consecutiveFailures = 0;
            NotifyChanged(file);
            return true;
        }

        private void OnVideoFailure()
        {
            _consecutiveFailures++;
            if (_playlist.Length > 1 && _consecutiveFailures < _playlist.Length)
                _failRetryAt = Environment.TickCount + 1500;
        }

        private void NotifyChanged(string file)
        {
            Action<string> handler = MediaChanged;
            if (handler != null) handler(file);
        }

        public bool Next()
        {
            return Step(1);
        }

        public bool Previous()
        {
            return Step(-1);
        }

        private bool Step(int delta)
        {
            if (_playlist.Length == 0 || _settings == null) return false;
            // Rotation at the end of the list follows the loop option of the media
            // currently being shown: images use ImageLoop, videos use VideoLoop.
            bool isImage = _playlistIndex >= 0 && _playlistIndex < _playlist.Length &&
                           Settings.IsImage(_playlist[_playlistIndex]);
            bool loop = isImage ? _settings.ImageLoop : _settings.VideoLoop;
            int next = _playlistIndex + delta;
            if (next >= _playlist.Length)
            {
                if (!loop && delta > 0) return false;
                next = 0;
            }
            else if (next < 0)
            {
                next = loop ? _playlist.Length - 1 : 0;
            }
            _playlistIndex = next;
            return PlayCurrent();
        }

        private bool LoadImage(string path)
        {
            try
            {
                // Copy out of the file so the source image is not locked for deletion/editing.
                Bitmap bmp;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (Image temp = Image.FromStream(fs, false, false))
                {
                    bmp = new Bitmap(temp);
                }
                ClearImage();
                _image = bmp;
                Invalidate();
                return true;
            }
            catch
            {
                return false;   // keep the previous frame instead of flashing black
            }
        }

        private void ClearImage()
        {
            if (_image != null)
            {
                _image.Dispose();
                _image = null;
            }
        }

        /// <summary>First child window (the DirectShow renderer) that is not 'exclude'.</summary>
        private IntPtr FindChild(IntPtr exclude)
        {
            IntPtr found = IntPtr.Zero;
            EnumChildWindows(Handle, delegate(IntPtr h, IntPtr l)
            {
                if (h == exclude) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>
        /// Crossfade: the old graph is paused on its last frame, the new graph is already
        /// running hidden, and its window is revealed with alpha 0 -> 255. Only during
        /// these ~350 ms are two graphs alive; the old one is released right after.
        /// </summary>
        private void BeginFade(VideoGraph old, IntPtr oldHwnd)
        {
            FinishFade();
            IntPtr newHwnd = oldHwnd != IntPtr.Zero ? FindChild(oldHwnd) : IntPtr.Zero;
            if (newHwnd == IntPtr.Zero)
            {
                // Renderer did not expose a child window: clean hard cut, still gapless.
                try { _video.VideoWindow.put_Visible(-1); } catch { }
                ClearImage();
                old.Dispose();
                return;
            }

            _oldVideo = old;
            _fadeHwnd = newHwnd;
            bool layered = false;
            try
            {
                int ex = GetWindowLong(newHwnd, GwlExStyle);
                SetWindowLong(newHwnd, GwlExStyle, ex | WsExLayered);
                layered = SetLayeredWindowAttributes(newHwnd, 0, 0, LwaAlpha);
                SetWindowPos(newHwnd, IntPtr.Zero, 0, 0, 0, 0,
                    SwpNoMove | SwpNoSize | SwpNoActivate);
                _video.VideoWindow.put_Visible(-1);
                ClearImage();
            }
            catch { }

            if (!layered || _settings == null || !_settings.VideoFade)
            {
                FinishFade();               // Win7 child layering or fade disabled
                return;
            }
            _fadeStep = 0;
            _fading = true;
            _fadeTimer.Start();
        }

        private void OnFadeTick(object sender, EventArgs e)
        {
            if (!_fading) { FinishFade(); return; }
            _fadeStep++;
            if (_fadeStep >= FadeSteps || _fadeHwnd == IntPtr.Zero || !IsWindow(_fadeHwnd))
            {
                FinishFade();
                return;
            }
            try
            {
                SetLayeredWindowAttributes(_fadeHwnd, 0,
                    (byte)Math.Min(255, _fadeStep * 255 / FadeSteps), LwaAlpha);
            }
            catch { FinishFade(); }
        }

        private void FinishFade()
        {
            _fadeTimer.Stop();
            if (_fadeHwnd != IntPtr.Zero)
            {
                try
                {
                    SetLayeredWindowAttributes(_fadeHwnd, 0, 255, LwaAlpha);
                    int ex = GetWindowLong(_fadeHwnd, GwlExStyle);
                    SetWindowLong(_fadeHwnd, GwlExStyle, ex & ~WsExLayered);
                }
                catch { }
                _fadeHwnd = IntPtr.Zero;
            }
            if (_oldVideo != null)
            {
                _oldVideo.Dispose();
                _oldVideo = null;
            }
            _fading = false;
        }

        /// <summary>
        /// Global hotkey: freeze the running video and paint the chosen still image;
        /// press again to reveal the video at the exact same frame. The DirectShow
        /// graph is never destroyed, so there is no reload / position loss.
        /// </summary>
        public void ToggleDesktopImage()
        {
            if (_desktopImageActive) LeaveDesktopImage();
            else EnterDesktopImage();
        }

        /// <summary>Re-align with the current settings (called when the panel saves).</summary>
        public void ApplyDesktopImageSettings(Settings s)
        {
            _settings = s;
            bool enabled = s != null && s.DesktopImageOnShowDesktop &&
                           !string.IsNullOrEmpty(s.DesktopImagePath);
            if (enabled) EnsureDesktopImage(); else ClearDesktopImage();

            if (_desktopImageActive)
            {
                if (enabled && _desktopImage != null) Invalidate();
                else LeaveDesktopImage();
            }
        }

        private void EnterDesktopImage()
        {
            if (_desktopImageActive || _settings == null ||
                !_settings.DesktopImageOnShowDesktop) return;
            if (!_isVideo || _video == null) return;   // a static wallpaper needs no swap
            if (_fading) FinishFade();
            if (!EnsureDesktopImage()) return;

            _desktopPausedVideo = !_paused;
            if (_desktopPausedVideo) { try { _video.Control.Pause(); } catch { } }
            // Mark first: hiding the renderer child triggers a repaint of this form,
            // and OnPaint must already be drawing the still image at that moment.
            _desktopImageActive = true;
            Invalidate();
            try { _video.VideoWindow.put_Visible(0); } catch { }
        }

        private void LeaveDesktopImage()
        {
            if (!_desktopImageActive) return;
            _desktopImageActive = false;
            if (_video != null)
            {
                try { _video.VideoWindow.put_Visible(-1); } catch { }
                // Honour a manual pause requested while the still image was shown.
                if (_desktopPausedVideo && !_paused)
                {
                    try { _video.Control.Run(); } catch { }
                }
            }
            _desktopPausedVideo = false;
            Invalidate();
        }

        /// <summary>Drop the swap state without touching the graph (used by SetMedia).</summary>
        private void AbandonDesktopImage()
        {
            _desktopImageActive = false;
            _desktopPausedVideo = false;
        }

        private void ClearDesktopImage()
        {
            if (_desktopImage != null)
            {
                _desktopImage.Dispose();
                _desktopImage = null;
            }
            _desktopImagePath = null;
        }

        /// <summary>
        /// Decode the still image once and cache it. Large images are downscaled to
        /// roughly the client area so the cache stays small (about one screen of RGBA).
        /// </summary>
        private bool EnsureDesktopImage()
        {
            string path = "";
            if (_settings != null && _settings.DesktopImageOnShowDesktop)
                path = _settings.DesktopImagePath ?? "";
            if (path.Length == 0 || !File.Exists(path) || !Settings.IsImage(path))
            {
                ClearDesktopImage();
                return false;
            }
            if (_desktopImage != null &&
                string.Equals(_desktopImagePath, path, StringComparison.OrdinalIgnoreCase))
                return true;

            ClearDesktopImage();
            _desktopImagePath = path;      // remember even on failure; avoids retry storms
            try
            {
                Bitmap bmp;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (Image temp = Image.FromStream(fs, false, false))
                {
                    bmp = new Bitmap(temp);
                }
                Size cs = NativeClientSize();
                if (cs.Width > 0 && cs.Height > 0 &&
                    (bmp.Width > cs.Width || bmp.Height > cs.Height))
                {
                    // "Cover" scale: never smaller than the client area, so UniformToFill
                    // never has to magnify the cached bitmap.
                    double scale = Math.Min(1.0, Math.Max((double)cs.Width / bmp.Width,
                        (double)cs.Height / bmp.Height));
                    int w = Math.Max(1, (int)Math.Round(bmp.Width * scale));
                    int h = Math.Max(1, (int)Math.Round(bmp.Height * scale));
                    Bitmap small = new Bitmap(w, h);
                    using (Graphics g = Graphics.FromImage(small))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(bmp, 0, 0, w, h);
                    }
                    bmp.Dispose();
                    bmp = small;
                }
                _desktopImage = bmp;
                return true;
            }
            catch { return false; }
        }

        public void ApplyStretch(string stretch)
        {
            _settings = _settings ?? new Settings();
            _settings.Stretch = stretch;
            // Always re-layout: a playing video must react immediately, and images need a repaint.
            ApplyVideoLayout();
            Invalidate();
        }

        public void ApplyAudioSettings(Settings settings)
        {
            _settings = settings;
            if (_video == null || _video.Audio == null) return;
            int volume = settings.Muted
                ? -10000
                : (int)Math.Round((settings.Volume / 100.0 - 1.0) * 10000.0);
            _video.Audio.put_Volume(Math.Max(-10000, Math.Min(0, volume)));
        }

        public bool TogglePause()
        {
            if (!_isVideo || _video == null || _video.Control == null) return _paused;
            if (_paused)
            {
                // While the still image is shown the renderer stays hidden; just record
                // the intent, LeaveDesktopImage() will call Run() on the way back.
                if (!_desktopImageActive) _video.Control.Run();
                _paused = false;
            }
            else
            {
                _video.Control.Pause();
                _paused = true;
            }
            return _paused;
        }

        public void Reload()
        {
            if (_settings == null) return;
            string root = _settings.Path;
            if (!_settings.FolderMode && _playlistIndex < _playlist.Length)
                root = _playlist[_playlistIndex];
            SetMedia(root, _settings);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Image img = _desktopImageActive ? _desktopImage : _image;
            if (img == null) return;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            string stretch = _settings != null ? _settings.Stretch : "UniformToFill";
            Size cs = NativeClientSize();
            Rectangle dest = GetDrawRect(img.Width, img.Height,
                cs.Width, cs.Height, stretch);
            e.Graphics.DrawImage(img, dest);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_isVideo) ApplyVideoLayout();
        }

        private void ApplyVideoLayout()
        {
            if (_video == null || _video.VideoWindow == null || !IsHandleCreated) return;
            Size cs = NativeClientSize();
            if (cs.Width <= 0 || cs.Height <= 0) return;

            int vw = 0, vh = 0;
            bool hasSize = DirectShow.Ok(_video.VideoWindow.GetMaxIdealImageSize(out vw, out vh)) && vw > 0 && vh > 0;
            if (!hasSize)
                hasSize = DirectShow.Ok(_video.VideoWindow.GetMinIdealImageSize(out vw, out vh)) && vw > 0 && vh > 0;
            // Some renderers report neither ideal size. Fall back to a 16:9 aspect so
            // "Uniform" / "UniformToFill" still differ instead of collapsing to full screen.
            if (!hasSize) { vw = 16; vh = 9; }

            string stretch = _settings != null ? _settings.Stretch : "UniformToFill";
            Rectangle dest = GetDrawRect(vw, vh, cs.Width, cs.Height, stretch);
            _video.VideoWindow.SetWindowPosition(dest.X, dest.Y, dest.Width, dest.Height);
        }

        private static Rectangle GetDrawRect(int srcW, int srcH, int dstW, int dstH, string stretch)
        {
            if (srcW <= 0 || srcH <= 0 || dstW <= 0 || dstH <= 0)
                return new Rectangle(0, 0, Math.Max(1, dstW), Math.Max(1, dstH));
            if (stretch == "Fill")
                return new Rectangle(0, 0, dstW, dstH);
            double scaleX = (double)dstW / srcW;
            double scaleY = (double)dstH / srcH;
            double scale = stretch == "Uniform" ? Math.Min(scaleX, scaleY) : Math.Max(scaleX, scaleY);
            int w = Math.Max(1, (int)Math.Round(srcW * scale));
            int h = Math.Max(1, (int)Math.Round(srcH * scale));
            return new Rectangle((dstW - w) / 2, (dstH - h) / 2, w, h);
        }

        private void OnWatchdog(object sender, EventArgs e)
        {
            // Media checks run at 250ms, but desktop-layer inspection stays at every 8s
            // and is skipped while a menu or dropdown is open: frequent shell polling
            // used to steal focus from the settings window and tray icon.
            _tick++;
            if (_tick % 32 == 0 && !AppState.Instance.IsUiBusy) AttachToDesktop(false);
            if (_fading) return;             // never rotate or restart during a crossfade
            if (_desktopImageActive) return; // frozen on the still image; keep exact position
            if (_settings == null || _playlist.Length == 0) return;

            if (_failRetryAt != 0 && Environment.TickCount >= _failRetryAt)
            {
                _failRetryAt = 0;
                Step(1);
                return;
            }
            if (_paused) return;

            if (!_isVideo)
            {
                if (_playlist.Length > 1)
                {
                    int seconds = Math.Max(1, _settings.SlideSeconds);
                    if (Environment.TickCount - _imageChangedAt >= seconds * 1000)
                        Step(1);
                }
                return;
            }

            if (_video == null || _video.Control == null || _video.Position == null) return;
            try
            {
                double pos, len;
                int hrPos = _video.Position.get_CurrentPosition(out pos);
                int hrLen = _video.Position.get_Duration(out len);
                int state;
                int hrState = _video.Control.GetState(0, out state);
                if (!DirectShow.Ok(hrPos) || !DirectShow.Ok(hrLen) || !DirectShow.Ok(hrState)) return;
                // Start the transition ~0.45s before the end, while a real frame is
                // still on screen; waiting for EOS can leave an empty renderer window.
                bool atEnd = len > 0 && pos >= len - 0.45;
                bool stopped = state == DirectShow.StateStopped;

                if (atEnd || stopped)
                {
                    if (_playlist.Length > 1)
                        Step(1);
                    else if (_settings.VideoLoop && len > 0)
                    {
                        _video.Position.put_CurrentPosition(0);
                        _video.Control.Run();
                    }
                }
                _lastVideoPos = pos;
            }
            catch { }
        }

        private void OnDisplayChanged(object sender, EventArgs e)
        {
            if (IsHandleCreated) BeginInvoke(new Action(delegate
            {
                AttachToDesktop(false);
                // The still-image cache is scaled to the client area; rebuild it for
                // the new resolution if it is currently in use.
                if (_settings != null && _settings.DesktopImageOnShowDesktop)
                {
                    ClearDesktopImage();
                    if (_desktopImageActive) EnsureDesktopImage();
                    Invalidate();
                }
            }));
        }

        private void AttachToDesktop(bool spawnIfNeeded)
        {
            if (!Visible || !IsHandleCreated) return;
            try
            {
                IntPtr hwnd = Handle;
                _workerW = DesktopHost.GetWorkerW(spawnIfNeeded);
                if (_workerW == IntPtr.Zero) return;
                if (DesktopHost.GetParentWindow(hwnd) != _workerW)
                    DesktopHost.Attach(hwnd, _workerW);
                else
                    DesktopHost.Reposition(hwnd, _workerW);
            }
            catch { /* Explorer may be restarting; retry on next tick */ }
        }

        private void StopMedia()
        {
            StopMedia(true);
        }

        private void StopMedia(bool clearImage)
        {
            FinishFade();
            if (_video != null)
            {
                _video.Dispose();
                _video = null;
            }
            _isVideo = false;
            if (clearImage) ClearImage();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
                AbandonDesktopImage();
                StopMedia();                 // ends any fade before the timers are disposed
                ClearDesktopImage();
                _watchdog.Stop();
                _watchdog.Dispose();
                _fadeTimer.Stop();
                _fadeTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
