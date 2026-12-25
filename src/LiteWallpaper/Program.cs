using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace LiteWallpaper
{
    internal static class Program
    {
        private static string _logPath;

        // Without DPI awareness GetSystemMetrics returns virtualized logical pixels while
        // Explorer's WorkerW uses physical pixels, which leaves black borders on scaled displays.
        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static void EnableDpiAwareness()
        {
            try
            {
                // PER_MONITOR_AWARE_V2 (-4), available since Win10 1607.
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            try { SetProcessDPIAware(); } catch { }
        }

        [STAThread]
        private static void Main()
        {
            EnableDpiAwareness();
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            AppState state = AppState.Instance;
            if (!state.AcquireSingleInstance())
            {
                state.SignalExistingInstance();
                return;
            }

            // The Run entry passes /autostart, which forces a silent tray-only launch
            // and enables the "preferred startup video" setting.
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (string.Equals(arg, "/autostart", StringComparison.OrdinalIgnoreCase))
                {
                    state.IsAutoStartLaunch = true;
                    break;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                if ((Control.ModifierKeys & Keys.Shift) != 0)
                    state.SkipStartupMedia = true; // Shift + launch: bypass saved wallpaper
                state.Start();
                Application.Run();
            }
            catch (Exception ex)
            {
                LogCrash(ex);
                MessageBox.Show("运行出错：" + ex.Message +
                    "\n\n详细信息已写入 " + (_logPath ?? "日志文件") +
                    "\n可尝试按住 Shift 双击启动以跳过上次的壁纸配置。",
                    "LiteWallpaper", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                state.Cleanup();
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            LogCrash(e.Exception);
            MessageBox.Show("运行出错：" + e.Exception.Message +
                "\n\n详细信息已写入 " + (_logPath ?? "日志文件"),
                "LiteWallpaper", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            LogCrash(e.ExceptionObject as Exception);
        }

        private static void LogCrash(Exception ex)
        {
            if (ex == null) return;
            try
            {
                if (_logPath == null)
                {
                    string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                    _logPath = Path.Combine(dir ?? Path.GetTempPath(), "LiteWallpaper-error.log");
                }
                string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | " +
                              ex.GetType().FullName + ": " + ex.Message + "\n" +
                              ex.StackTrace + "\n\n";
                File.AppendAllText(_logPath, text);
            }
            catch { }
        }
    }
}
