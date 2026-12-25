using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LiteWallpaper
{
    /// <summary>Application state and coordination for the single-process WinForms edition.</summary>
    internal sealed class AppState
    {
        private const string MutexName = @"Local\LiteWallpaper_SingleInstance";
        private const string ShowEventName = @"Local\LiteWallpaper_ShowPanel";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "LiteWallpaper";

        private static readonly AppState _instance = new AppState();
        public static AppState Instance { get { return _instance; } }

        private Mutex _mutex;
        private EventWaitHandle _showEvent;
        private Thread _signalThread;
        private DesktopSwitch _desktopSwitch;

        public bool IsExiting;
        public bool SkipStartupMedia;
        /// <summary>True when this launch came from the startup Run entry (/autostart).</summary>
        public bool IsAutoStartLaunch;
        /// <summary>True while the tray menu or a combo dropdown is open.</summary>
        public bool IsUiBusy;
        public Settings Config;
        public WallpaperForm Wallpaper;
        public TrayController Tray;
        public MainForm Panel;

        public bool AcquireSingleInstance()
        {
            bool createdNew;
            _mutex = new Mutex(true, MutexName, out createdNew);
            return createdNew;
        }

        public void SignalExistingInstance()
        {
            try
            {
                using (EventWaitHandle evt = EventWaitHandle.OpenExisting(ShowEventName))
                    evt.Set();
            }
            catch { }
        }

        public void Start()
        {
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            _signalThread = new Thread(ListenForShowSignal);
            _signalThread.IsBackground = true;
            _signalThread.Start();

            Config = Settings.Load();
            Config.AutoStart = IsAutoStartEnabled();
            EnsureAutoStartCommand();

            Wallpaper = new WallpaperForm();
            Wallpaper.MediaFailed += OnMediaFailed;
            Wallpaper.MediaChanged += OnMediaChanged;
            ApplyStartupWallpaper();
            SkipStartupMedia = false;

            Tray = new TrayController(ShowPanel, ReloadWallpaper, TogglePause, NextWallpaper,
                                      InstallCodec, ExitApp, SetAutoStart, SetStretch);
            Tray.SetAutoStart(Config.AutoStart);
            Tray.SetStretch(Config.Stretch);
            UpdateTrayState();

            Panel = new MainForm();
            // Force the handle on the UI thread: a tray-only start never shows the panel,
            // but a later single-instance signal needs a valid handle for BeginInvoke.
            Panel.CreateControl();
            // Wallpaper Engine style: silent start, the panel only appears from the tray
            // (double-click or "打开设置"). Auto-start launches are always silent.
            if (!Config.StartMinimizedToTray && !IsAutoStartLaunch) ShowPanel();

            // Global hotkey swaps the video for a still image and back without
            // destroying the DirectShow graph, so playback resumes at the same frame.
            _desktopSwitch = new DesktopSwitch(ToggleDesktopImage, Config.DesktopImageHotkey);
            if (!_desktopSwitch.IsRegistered && Tray != null)
                Tray.ShowBalloon("快捷键 " + _desktopSwitch.Hotkey +
                    " 注册失败，可能已被其他软件占用，请在设置里换一个组合");
        }

        private void ToggleDesktopImage()
        {
            if (Wallpaper == null) return;
            Action apply = delegate { if (Wallpaper != null) Wallpaper.ToggleDesktopImage(); };
            if (Wallpaper.IsHandleCreated) Wallpaper.BeginInvoke(apply);
            else apply();
        }

        /// <summary>Register a new global hotkey chosen in the settings panel.</summary>
        /// <returns>The combination actually in effect (may fall back to the previous one).</returns>
        public string SetDesktopHotkey(string combo)
        {
            string applied = _desktopSwitch == null ? combo : _desktopSwitch.SetHotkey(combo);
            bool ok = applied != null;
            Config.DesktopImageHotkey = ok ? applied : combo;
            Config.Save();
            if (Tray != null && !ok)
                Tray.ShowBalloon("快捷键 " + combo + " 注册失败，可能已被其他软件占用");
            if (Panel != null)
                Panel.SetStatus(ok ? "快捷键已设为 " + applied : "快捷键已被占用，请换一个组合");
            return Config.DesktopImageHotkey;
        }

        private void ListenForShowSignal()
        {
            try
            {
                while (!IsExiting)
                {
                    _showEvent.WaitOne();
                    if (Panel != null && Panel.IsHandleCreated)
                        Panel.BeginInvoke(new Action(ShowPanel));
                }
            }
            catch { }
        }

        public void ShowPanel()
        {
            if (Panel == null || IsExiting) return;
            if (!Panel.Visible) Panel.Show();
            if (Panel.WindowState == FormWindowState.Minimized)
                Panel.WindowState = FormWindowState.Normal;
            Panel.Activate();
        }

        public bool ApplyWallpaper()
        {
            if (Wallpaper == null || Config == null || SkipStartupMedia) return false;
            bool valid = !string.IsNullOrEmpty(Config.Path) &&
                         (Directory.Exists(Config.Path) || File.Exists(Config.Path));
            bool ok = valid ? Wallpaper.SetMedia(Config.Path, Config) : Wallpaper.SetMedia(null, Config);
            UpdateTrayState();
            return ok;
        }

        public void ReloadWallpaper()
        {
            if (Wallpaper == null) return;
            Wallpaper.Reload();
            UpdateTrayState();
        }

        /// <summary>
        /// On an auto-start launch, optionally play a preferred file first. The saved
        /// Path/FolderMode are left intact, so the normal wallpaper returns next launch.
        /// </summary>
        private void ApplyStartupWallpaper()
        {
            string pref = Config.StartupPath;
            if (!IsAutoStartLaunch || Wallpaper == null || SkipStartupMedia ||
                string.IsNullOrEmpty(pref) || !(File.Exists(pref) || Directory.Exists(pref)))
            {
                ApplyWallpaper();
                return;
            }

            bool folder = Directory.Exists(pref);
            string path = pref;
            string first = null;

            if (!Config.StartupRotate)
            {
                // No rotation: play only the preferred item (a folder picks its first file).
                if (folder)
                {
                    string[] list = Settings.GetFolderPlaylist(pref);
                    path = list.Length > 0 ? list[0] : null;
                    folder = false;
                }
            }
            else if (!folder)
            {
                // Rotation: use the containing folder as playlist, starting at the preferred item.
                string dir = Path.GetDirectoryName(pref);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir) &&
                    Settings.GetFolderPlaylist(dir).Length > 0)
                {
                    path = dir;
                    folder = true;
                    first = pref;
                }
            }

            Wallpaper.SetMedia(path, Config, folder, first);
            UpdateTrayState();
        }

        public void TogglePause()
        {
            if (Wallpaper == null) return;
            Wallpaper.TogglePause();
            UpdateTrayState();
        }

        public void NextWallpaper()
        {
            if (Wallpaper == null) return;
            Wallpaper.Next();
            UpdateTrayState();
        }

        /// <summary>Switch display mode while a video is playing, from the UI or the tray menu.</summary>
        public void SetStretch(string value)
        {
            if (value != "UniformToFill" && value != "Uniform" && value != "Fill") return;
            Config.Stretch = value;
            Config.Save();
            if (Wallpaper != null) Wallpaper.ApplyStretch(value);
            if (Tray != null) Tray.SetStretch(value);
            if (Panel != null) Panel.SetStretch(value);
        }

        public void UpdateTrayState()
        {
            if (Tray == null || Wallpaper == null) return;
            Tray.SetVideoState(Wallpaper.IsVideo, Wallpaper.IsPaused);
            Tray.SetPlaylistState(Wallpaper.PlaylistCount > 1);
        }

        public void SetAutoStart(bool enabled)
        {
            Config.AutoStart = enabled;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key != null)
                    {
                        if (enabled)
                        {
                            string exe = Assembly.GetExecutingAssembly().Location;
                            if (exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                                key.SetValue(RunValueName, "\"" + exe + "\" /autostart");
                        }
                        else
                        {
                            key.DeleteValue(RunValueName, false);
                        }
                    }
                }
            }
            catch { }
            Config.Save();
        }

        /// <summary>Upgrade old Run entries so auto-start launches can be told apart.</summary>
        private void EnsureAutoStartCommand()
        {
            if (!Config.AutoStart) return;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    string value = key.GetValue(RunValueName) as string;
                    if (!string.IsNullOrEmpty(value) &&
                        value.IndexOf("/autostart", StringComparison.OrdinalIgnoreCase) >= 0) return;
                    string exe = Assembly.GetExecutingAssembly().Location;
                    if (exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        key.SetValue(RunValueName, "\"" + exe + "\" /autostart");
                }
            }
            catch { }
        }

        private static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                    return key != null && key.GetValue(RunValueName) != null;
            }
            catch { return false; }
        }

        private void InstallCodec()
        {
            LavInstaller.InstallFromMenu();
        }

        private void OnMediaFailed(string message)
        {
            if (Tray != null)
                Tray.ShowBalloon("视频无法播放：" + message);
            if (Panel != null)
                Panel.SetStatus("视频解码失败：" + message);
            LavInstaller.OfferInstall(message);
        }

        private void OnMediaChanged(string file)
        {
            if (Panel != null)
                Panel.RefreshMediaInfo(file);
        }

        public void ExitApp()
        {
            IsExiting = true;
            Application.Exit();
        }

        public void Cleanup()
        {
            IsExiting = true;
            if (_desktopSwitch != null) _desktopSwitch.Dispose();
            if (Tray != null) Tray.Dispose();
            if (Wallpaper != null) Wallpaper.Dispose();
            if (_mutex != null)
            {
                try { _mutex.ReleaseMutex(); } catch { }
                _mutex.Dispose();
            }
        }
    }
}
