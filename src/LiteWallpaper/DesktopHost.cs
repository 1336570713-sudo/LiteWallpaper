using System;
using System.Runtime.InteropServices;
using System.Text;

namespace LiteWallpaper
{
    /// <summary>
    /// Hosts the wallpaper window on the Windows "WorkerW" layer: behind desktop icons,
    /// in front of the desktop background. No installation, no shell extension required.
    ///
    /// WorkerW discovery / raised-desktop handling adapted from Lively Wallpaper
    /// (https://github.com/lively-community/lively, GPL-3.0):
    /// DesktopUtil.cs, WindowUtil.cs and WinDesktopCore.cs.
    /// </summary>
    internal static class DesktopHost
    {
        private const uint WM_SPAWN_WORKER = 0x052C;
        private const uint SMTO_NORMAL = 0x0000;
        private const int SM_XVIRTUALSCREEN = 76;
        private const int SM_YVIRTUALSCREEN = 77;
        private const int SM_CXVIRTUALSCREEN = 78;
        private const int SM_CYVIRTUALSCREEN = 79;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
            uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll")]
        private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        private static string GetClassName(IntPtr hWnd)
        {
            StringBuilder sb = new StringBuilder(128);
            GetClassName(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        /// <summary>Find the empty WorkerW layer used for desktop wallpapers.</summary>
        public static IntPtr GetWorkerW(bool spawnIfNeeded)
        {
            IntPtr progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return IntPtr.Zero;

            if (spawnIfNeeded)
            {
                IntPtr result;
                // 0x052C directs Progman to spawn a WorkerW behind the desktop icons.
                SendMessageTimeout(progman, WM_SPAWN_WORKER, new IntPtr(0xD), new IntPtr(1),
                    SMTO_NORMAL, 1000, out result);
            }

            IntPtr workerW = IntPtr.Zero;
            IntPtr fallback = IntPtr.Zero;

            EnumWindows(delegate(IntPtr hwnd, IntPtr lParam)
            {
                if (fallback == IntPtr.Zero && GetClassName(hwnd) == "WorkerW" &&
                    FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero)
                {
                    fallback = hwnd;
                }

                IntPtr shellView = FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (shellView != IntPtr.Zero)
                {
                    // Classic layout (Win10): the wallpaper WorkerW is the next top-level sibling.
                    workerW = FindWindowEx(IntPtr.Zero, hwnd, "WorkerW", null);
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            if (workerW == IntPtr.Zero)
            {
                // Win11 "raised desktop" with layered ShellView: WorkerW is a child of Progman.
                if ((GetWindowLong(progman, GWL_EXSTYLE) & WS_EX_NOREDIRECTIONBITMAP) != 0)
                    workerW = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            }

            if (workerW == IntPtr.Zero)
                workerW = fallback != IntPtr.Zero ? fallback : progman; // Win7 fallback

            return workerW;
        }

        /// <summary>Attach a window handle to the desktop layer and stretch over all monitors.</summary>
        public static bool Attach(IntPtr hwnd, IntPtr workerW)
        {
            if (hwnd == IntPtr.Zero || workerW == IntPtr.Zero) return false;

            // WS_EX_TRANSPARENT: clicks pass through to desktop icons / context menu.
            // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE: keep out of taskbar / Win10 Task View.
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE,
                exStyle | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);

            SetParent(hwnd, workerW);
            ResetCache();
            // Pin the Z order once at attach time. Later resizes must NOT touch Z order:
            // changing it closes open combo boxes and tray menus.
            SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            return Reposition(hwnd, workerW);
        }

        private static IntPtr _lastHost;
        private static IntPtr _lastWindow;
        private static int _lastX, _lastY, _lastW, _lastH;

        /// <summary>Drop the cached geometry after SetParent so the next reposition is forced.</summary>
        public static void ResetCache()
        {
            _lastHost = IntPtr.Zero;
            _lastWindow = IntPtr.Zero;
        }

        /// <summary>Keep the wallpaper covering the whole virtual screen (multi-monitor / DPI changes).</summary>
        public static bool Reposition(IntPtr hwnd, IntPtr workerW)
        {
            RECT hostRect;
            GetWindowRect(workerW, out hostRect);
            int hostW = hostRect.Right - hostRect.Left;
            int hostH = hostRect.Bottom - hostRect.Top;
            int vx = GetSystemMetrics(SM_XVIRTUALSCREEN);
            int vy = GetSystemMetrics(SM_YVIRTUALSCREEN);
            int vw = GetSystemMetrics(SM_CXVIRTUALSCREEN);
            int vh = GetSystemMetrics(SM_CYVIRTUALSCREEN);

            // WorkerW is normally a real, DPI-aware top-level window covering the whole
            // virtual screen. Its physical rect is the most reliable source; the metrics
            // are only a fallback / used for multi-monitor offsets.
            int w = hostW > 0 ? hostW : vw;
            int h = hostH > 0 ? hostH : vh;
            int x, y;
            if (vw > 0 && vh > 0 && (vw != hostW || vh != hostH))
            {
                w = vw;
                h = vh;
                x = vx - hostRect.Left;
                y = vy - hostRect.Top;
            }
            else
            {
                x = 0;
                y = 0;
            }
            if (w <= 0 || h <= 0) return false;

            // The watchdog calls this every second. Skip SetWindowPos when the geometry
            // is unchanged: repeated repositioning can disturb open combo boxes / menus.
            if (_lastHost == workerW && _lastWindow == hwnd &&
                _lastX == x && _lastY == y && _lastW == w && _lastH == h)
                return true;

            bool ok = SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h,
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            if (ok)
            {
                _lastHost = workerW;
                _lastWindow = hwnd;
                _lastX = x; _lastY = y; _lastW = w; _lastH = h;
            }
            return ok;
        }

        public static IntPtr GetParentWindow(IntPtr hwnd)
        {
            return GetParent(hwnd);
        }
    }
}
