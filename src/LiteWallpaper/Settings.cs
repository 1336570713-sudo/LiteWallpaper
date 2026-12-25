using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace LiteWallpaper
{
    /// <summary>Portable settings stored as a small INI file next to the executable.</summary>
    public sealed class Settings
    {
        public string Path { get; set; }
        public bool FolderMode { get; set; }
        public string Stretch { get; set; }
        public bool ImageLoop { get; set; }
        public bool VideoLoop { get; set; }
        public bool Muted { get; set; }
        public int Volume { get; set; }
        public int SlideSeconds { get; set; }
        public bool AutoStart { get; set; }
        public bool ShowWindowOnStart { get; set; }
        /// <summary>Wallpaper Engine style: start silently, panel only from the tray.</summary>
        public bool StartMinimizedToTray { get; set; }
        /// <summary>Preferred media file (or folder) to play when launched by auto-start.</summary>
        public string StartupPath { get; set; }
        /// <summary>Whether auto-start rotates the rest of the folder after the preferred item.</summary>
        public bool StartupRotate { get; set; }
        /// <summary>Crossfade between two videos instead of a hard cut.</summary>
        public bool VideoFade { get; set; }
        /// <summary>Enable the global hotkey that swaps the video for a still image (legacy key name kept).</summary>
        public bool DesktopImageOnShowDesktop { get; set; }
        /// <summary>Image displayed while the hotkey swap is active; cached in memory at screen size.</summary>
        public string DesktopImagePath { get; set; }
        /// <summary>Global hotkey text, e.g. "Ctrl+Alt+D". Empty/invalid falls back to the default.</summary>
        public string DesktopImageHotkey { get; set; }

        private static string _configPath;

        public Settings()
        {
            Path = "";
            FolderMode = false;
            Stretch = "UniformToFill";
            ImageLoop = true;
            VideoLoop = true;
            Muted = true;
            Volume = 50;
            SlideSeconds = 6;
            AutoStart = false;
            ShowWindowOnStart = false;
            StartMinimizedToTray = true;
            StartupPath = "";
            StartupRotate = true;
            VideoFade = true;
            DesktopImageOnShowDesktop = false;
            DesktopImagePath = "";
            DesktopImageHotkey = HotkeyCombo.DefaultText;
        }

        public static string ConfigPath
        {
            get
            {
                if (_configPath == null)
                {
                    string exeDir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                    _configPath = System.IO.Path.Combine(exeDir, "LiteWallpaper.ini");
                }
                return _configPath;
            }
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (!File.Exists(ConfigPath)) return s;
                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string raw in File.ReadAllLines(ConfigPath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("[")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                string v;
                if (map.TryGetValue("Path", out v)) s.Path = v;
                if (map.TryGetValue("FolderMode", out v)) s.FolderMode = ParseBool(v, false);
                if (map.TryGetValue("Stretch", out v) &&
                    (v == "UniformToFill" || v == "Uniform" || v == "Fill")) s.Stretch = v;
                // Legacy single "Loop" key: apply to both options on upgrade.
                if (map.TryGetValue("Loop", out v))
                {
                    bool legacy = ParseBool(v, true);
                    s.ImageLoop = legacy;
                    s.VideoLoop = legacy;
                }
                if (map.TryGetValue("ImageLoop", out v)) s.ImageLoop = ParseBool(v, true);
                if (map.TryGetValue("VideoLoop", out v)) s.VideoLoop = ParseBool(v, true);
                if (map.TryGetValue("Muted", out v)) s.Muted = ParseBool(v, true);
                if (map.TryGetValue("Volume", out v))
                {
                    int vol;
                    if (int.TryParse(v, out vol)) s.Volume = Math.Max(0, Math.Min(100, vol));
                }
                if (map.TryGetValue("SlideSeconds", out v))
                {
                    int sec;
                    if (int.TryParse(v, out sec)) s.SlideSeconds = Math.Max(1, Math.Min(600, sec));
                }
                if (map.TryGetValue("AutoStart", out v)) s.AutoStart = ParseBool(v, false);
                // ShowWindowOnStart is the legacy key: it is no longer read (the new
                // default is silent-to-tray), but Save() still writes it in sync so an
                // older build sharing this ini behaves consistently.
                if (map.TryGetValue("StartMinimizedToTray", out v))
                    s.StartMinimizedToTray = ParseBool(v, true);
                if (map.TryGetValue("StartupPath", out v)) s.StartupPath = v;
                if (map.TryGetValue("StartupRotate", out v)) s.StartupRotate = ParseBool(v, true);
                if (map.TryGetValue("VideoFade", out v)) s.VideoFade = ParseBool(v, true);
                if (map.TryGetValue("DesktopImageOnShowDesktop", out v))
                    s.DesktopImageOnShowDesktop = ParseBool(v, false);
                if (map.TryGetValue("DesktopImagePath", out v)) s.DesktopImagePath = v;
                if (map.TryGetValue("DesktopImageHotkey", out v))
                {
                    HotkeyCombo combo;
                    if (HotkeyCombo.TryParse(v, out combo)) s.DesktopImageHotkey = combo.Text;
                }
            }
            catch { /* keep defaults if config is unreadable */ }
            return s;
        }

        public bool Save()
        {
            // Keep the legacy key in sync so an older build reading this ini behaves the same.
            ShowWindowOnStart = !StartMinimizedToTray;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[Wallpaper]");
            sb.AppendLine("Path=" + Path);
            sb.AppendLine("FolderMode=" + (FolderMode ? "True" : "False"));
            sb.AppendLine("Stretch=" + Stretch);
            sb.AppendLine("ImageLoop=" + (ImageLoop ? "True" : "False"));
            sb.AppendLine("VideoLoop=" + (VideoLoop ? "True" : "False"));
            sb.AppendLine("Muted=" + (Muted ? "True" : "False"));
            sb.AppendLine("Volume=" + Volume.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("SlideSeconds=" + SlideSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("AutoStart=" + (AutoStart ? "True" : "False"));
            sb.AppendLine("ShowWindowOnStart=" + (ShowWindowOnStart ? "True" : "False"));
            sb.AppendLine("StartMinimizedToTray=" + (StartMinimizedToTray ? "True" : "False"));
            sb.AppendLine("StartupPath=" + StartupPath);
            sb.AppendLine("StartupRotate=" + (StartupRotate ? "True" : "False"));
            sb.AppendLine("VideoFade=" + (VideoFade ? "True" : "False"));
            sb.AppendLine("DesktopImageOnShowDesktop=" + (DesktopImageOnShowDesktop ? "True" : "False"));
            sb.AppendLine("DesktopImagePath=" + DesktopImagePath);
            sb.AppendLine("DesktopImageHotkey=" + DesktopImageHotkey);
            try
            {
                File.WriteAllText(ConfigPath, sb.ToString(), new UTF8Encoding(false));
                return true;
            }
            catch
            {
                // Portable directory may be read-only (e.g. Program Files): fall back to user profile.
                try
                {
                    string dir = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "LiteWallpaper");
                    Directory.CreateDirectory(dir);
                    _configPath = System.IO.Path.Combine(dir, "LiteWallpaper.ini");
                    File.WriteAllText(ConfigPath, sb.ToString(), new UTF8Encoding(false));
                    return true;
                }
                catch { return false; }
            }
        }

        private static bool ParseBool(string value, bool fallback)
        {
            bool result;
            if (bool.TryParse(value, out result)) return result;
            if (value == "1") return true;
            if (value == "0") return false;
            return fallback;
        }

        public static bool IsImage(string path)
        {
            string ext = System.IO.Path.GetExtension(path ?? "").ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" ||
                   ext == ".gif" || ext == ".tif" || ext == ".tiff" || ext == ".webp" ||
                   ext == ".ico" || ext == ".wdp" || ext == ".jfif";
        }

        public static bool IsSupportedMedia(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (IsImage(path)) return true;
            return ext == ".mp4" || ext == ".m4v" || ext == ".wmv" || ext == ".avi" ||
                   ext == ".mkv" || ext == ".mov" || ext == ".webm" || ext == ".mpg" ||
                   ext == ".mpeg" || ext == ".flv" || ext == ".3gp" || ext == ".ts";
        }

        /// <summary>Returns supported media files in a folder, sorted by file name.</summary>
        public static string[] GetFolderPlaylist(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return new string[0];
            List<string> files = new List<string>();
            try
            {
                foreach (string f in Directory.GetFiles(folder))
                    if (IsSupportedMedia(f)) files.Add(f);
            }
            catch { return new string[0]; }
            files.Sort(delegate(string a, string b)
            {
                return string.Compare(System.IO.Path.GetFileName(a), System.IO.Path.GetFileName(b),
                    StringComparison.OrdinalIgnoreCase);
            });
            return files.ToArray();
        }
    }
}
