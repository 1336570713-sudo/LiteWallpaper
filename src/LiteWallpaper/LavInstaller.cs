using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace LiteWallpaper
{
    /// <summary>
    /// Optional bundled LAV Filters installer. Offered automatically when DirectShow
    /// cannot decode a video, so the portable app stays tiny but can fix its own codecs.
    /// </summary>
    internal static class LavInstaller
    {
        private static bool _promptShown;

        private static string FindInstaller()
        {
            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            if (string.IsNullOrEmpty(dir)) return null;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "LAVFilters*.exe"))
                    if (File.Exists(f)) return f;
                string tools = Path.Combine(dir, "tools");
                if (Directory.Exists(tools))
                    foreach (string f in Directory.GetFiles(tools, "LAVFilters*.exe"))
                        if (File.Exists(f)) return f;
            }
            catch { }
            return null;
        }

        public static bool IsAvailable { get { return FindInstaller() != null; } }

        /// <summary>Shows a one-time prompt asking whether to install the bundled decoder.</summary>
        public static void OfferInstall(string reason)
        {
            if (_promptShown) return;
            _promptShown = true;
            string installer = FindInstaller();
            string message = "视频无法播放：" + reason + "\n\n";
            if (installer == null)
            {
                message += "系统缺少对应的 DirectShow 解码器。可前往 github.com/Nevcairiel/LAVFilters 下载安装 LAV Filters。";
                MessageBox.Show(message, "LiteWallpaper · 解码器提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            message += "已随本软件附带 LAV Filters 安装包，是否现在安装？\n" +
                       "（会请求管理员权限；安装完成后请点「重新加载」重试）";
            if (MessageBox.Show(message, "LiteWallpaper · 安装解码器",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            LaunchInstaller(installer);
        }

        /// <summary>Explicit install from the tray menu (not limited to one prompt).</summary>
        public static void InstallFromMenu()
        {
            string installer = FindInstaller();
            if (installer == null)
            {
                MessageBox.Show("未找到随附的 LAV Filters 安装包。\n请将其放在 LiteWallpaper.exe 同目录，或前往 github.com/Nevcairiel/LAVFilters 下载。",
                    "LiteWallpaper", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            LaunchInstaller(installer);
        }

        private static void LaunchInstaller(string installer)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(installer);
                psi.UseShellExecute = true;
                psi.Verb = "runas"; // UAC elevation is required to register DirectShow filters.
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法启动安装程序：" + ex.Message +
                    "\n\n可手动右键「以管理员身份运行」：\n" + installer,
                    "LiteWallpaper", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
