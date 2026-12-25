using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using WinForms = System.Windows.Forms;

namespace LiteWallpaper
{
    /// <summary>System tray icon with a minimal context menu.</summary>
    internal sealed class TrayController : IDisposable
    {
        private static readonly string[] StretchValues = { "UniformToFill", "Uniform", "Fill" };
        private static readonly string[] StretchLabels =
        {
            "填充（铺满并裁剪）",
            "适应（完整显示视频）",
            "拉伸（不保持比例）"
        };

        private readonly WinForms.NotifyIcon _icon;
        private readonly WinForms.ToolStripMenuItem _pauseItem;
        private readonly WinForms.ToolStripMenuItem _nextItem;
        private readonly WinForms.ToolStripMenuItem _autoStartItem;
        private readonly WinForms.ToolStripMenuItem[] _stretchItems;

        public TrayController(Action onShow, Action onReload, Action onTogglePause,
                              Action onNext, Action onInstallCodec, Action onExit,
                              Action<bool> onToggleAutoStart, Action<string> onSetStretch)
        {
            _icon = new WinForms.NotifyIcon();
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
            {
                _icon.Icon = stream != null ? new Icon(stream) : SystemIcons.Application;
            }
            _icon.Text = "LiteWallpaper";
            _icon.Visible = true;
            _icon.DoubleClick += delegate { onShow(); };

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();

            WinForms.ToolStripMenuItem showItem = new WinForms.ToolStripMenuItem("打开设置");
            showItem.Click += delegate { onShow(); };
            menu.Items.Add(showItem);

            _pauseItem = new WinForms.ToolStripMenuItem("暂停播放");
            _pauseItem.Click += delegate { onTogglePause(); };
            menu.Items.Add(_pauseItem);

            _nextItem = new WinForms.ToolStripMenuItem("下一个壁纸");
            _nextItem.Click += delegate { onNext(); };
            menu.Items.Add(_nextItem);

            WinForms.ToolStripMenuItem reloadItem = new WinForms.ToolStripMenuItem("重新加载");
            reloadItem.Click += delegate { onReload(); };
            menu.Items.Add(reloadItem);

            WinForms.ToolStripMenuItem stretchItem = new WinForms.ToolStripMenuItem("显示方式");
            _stretchItems = new WinForms.ToolStripMenuItem[StretchValues.Length];
            for (int i = 0; i < StretchValues.Length; i++)
            {
                int index = i;
                _stretchItems[i] = new WinForms.ToolStripMenuItem(StretchLabels[i]);
                _stretchItems[i].Click += delegate { onSetStretch(StretchValues[index]); };
                stretchItem.DropDownItems.Add(_stretchItems[i]);
            }
            menu.Items.Add(stretchItem);

            WinForms.ToolStripMenuItem codecItem = new WinForms.ToolStripMenuItem("安装 LAV 解码器");
            codecItem.Click += delegate { onInstallCodec(); };
            menu.Items.Add(codecItem);

            menu.Items.Add(new WinForms.ToolStripSeparator());

            _autoStartItem = new WinForms.ToolStripMenuItem("开机自启");
            _autoStartItem.CheckOnClick = true;
            _autoStartItem.CheckedChanged += delegate { onToggleAutoStart(_autoStartItem.Checked); };
            menu.Items.Add(_autoStartItem);

            menu.Items.Add(new WinForms.ToolStripSeparator());

            WinForms.ToolStripMenuItem exitItem = new WinForms.ToolStripMenuItem("退出");
            exitItem.Click += delegate { onExit(); };
            menu.Items.Add(exitItem);

            menu.Opening += delegate { AppState.Instance.IsUiBusy = true; };
            menu.Closed += delegate { AppState.Instance.IsUiBusy = false; };
            _icon.ContextMenuStrip = menu;
        }

        public void SetVideoState(bool isVideo, bool paused)
        {
            _pauseItem.Enabled = isVideo;
            _pauseItem.Text = paused ? "继续播放" : "暂停播放";
        }

        public void SetPlaylistState(bool hasMultiple)
        {
            _nextItem.Enabled = hasMultiple;
        }

        public void SetAutoStart(bool enabled)
        {
            _autoStartItem.Checked = enabled;
        }

        public void SetStretch(string value)
        {
            for (int i = 0; i < StretchValues.Length; i++)
                _stretchItems[i].Checked = StretchValues[i] == value;
        }

        public void ShowBalloon(string text)
        {
            _icon.ShowBalloonTip(2000, "LiteWallpaper", text, WinForms.ToolTipIcon.Info);
        }

        public void Dispose()
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
    }
}
