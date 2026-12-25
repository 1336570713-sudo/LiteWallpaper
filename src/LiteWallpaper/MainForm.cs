using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LiteWallpaper
{
    public sealed class MainForm : Form
    {
        private static readonly Color Accent = Color.FromArgb(0x25, 0x63, 0xEB);
        private static readonly Color AccentHover = Color.FromArgb(0x1D, 0x4E, 0xD8);
        private static readonly Color TextPrimary = Color.FromArgb(0x1E, 0x29, 0x3B);
        private static readonly Color TextSecondary = Color.FromArgb(0x64, 0x74, 0x8B);
        private static readonly Color BorderSoft = Color.FromArgb(0xE2, 0xE8, 0xF0);
        private static readonly Color BorderDrop = Color.FromArgb(0xCB, 0xD5, 0xE1);

        private readonly Panel _dropZone;
        private readonly Label _fileTypeText;
        private readonly Label _fileNameText;
        private readonly ComboBox _stretchCombo;
        private readonly TextBox _slideInput;
        private readonly CheckBox _imageLoopCheck;
        private readonly CheckBox _videoLoopCheck;
        private readonly CheckBox _muteCheck;
        private readonly CheckBox _videoFadeCheck;
        private readonly TrackBar _volumeSlider;
        private readonly Label _volumeText;
        private readonly CheckBox _autoStartCheck;
        private readonly Label _startupFileText;
        private readonly CheckBox _startupRotateCheck;
        private readonly CheckBox _startMinimizedCheck;
        private readonly CheckBox _desktopImageCheck;
        private readonly Label _desktopImageText;
        private readonly Label _hotkeyText;
        private readonly Label _statusText;
        private readonly Button _pauseButton;
        private readonly Button _nextButton;

        private AppState State { get { return AppState.Instance; } }
        private string _currentPath;
        private bool _folderMode;
        private bool _loading;
        private bool _capturingHotkey;

        public MainForm()
        {
            Text = "LiteWallpaper · 轻量壁纸";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(470, 886);
            AutoScroll = true;              // small / scaled displays can scroll to the lower options
            BackColor = Color.FromArgb(0xF8, 0xFA, 0xFC);
            Font = new Font("Microsoft YaHei UI", 9F);
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragLeave += OnDragLeave;
            DragDrop += OnDrop;

            int left = 20;
            int right = ClientSize.Width - 20;
            int y = 16;

            Label title = new Label
            {
                Text = "LiteWallpaper",
                Font = new Font(Font.FontFamily, 16F, FontStyle.Bold),
                ForeColor = TextPrimary,
                Location = new Point(left, y),
                AutoSize = true
            };
            Controls.Add(title);
            Label subtitle = new Label
            {
                Text = "本地图片 / 视频动态壁纸 · 便携版 · 低内存占用",
                Font = new Font(Font.FontFamily, 9F),
                ForeColor = TextSecondary,
                Location = new Point(left, y + 30),
                AutoSize = true
            };
            Controls.Add(subtitle);
            y += 62;

            _dropZone = new Panel
            {
                Location = new Point(left, y),
                Size = new Size(right - left, 88),
                BackColor = Color.White,
                BorderStyle = BorderStyle.None
            };
            _dropZone.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(BorderDrop, 1.5f))
                    e.Graphics.DrawRectangle(pen, 0, 0, _dropZone.Width - 1, _dropZone.Height - 1);
            };
            _fileTypeText = new Label
            {
                Text = "未选择壁纸",
                ForeColor = Accent,
                Font = new Font(Font.FontFamily, 9F, FontStyle.Bold),
                Location = new Point(14, 10),
                AutoSize = true
            };
            _fileNameText = new Label
            {
                Text = "选择单个图片/视频，或将文件与文件夹拖到此处",
                ForeColor = TextPrimary,
                Location = new Point(14, 34),
                Size = new Size(_dropZone.Width - 28, 42)
            };
            _dropZone.Controls.Add(_fileTypeText);
            _dropZone.Controls.Add(_fileNameText);
            Controls.Add(_dropZone);
            y += 100;

            Button pickImage = MakeButton("选择图片", true, 94);
            pickImage.Location = new Point(left, y);
            pickImage.Click += OnPickImage;
            Button pickVideo = MakeButton("选择视频", true, 94);
            pickVideo.Location = new Point(left + 102, y);
            pickVideo.Click += OnPickVideo;
            Button pickFolder = MakeButton("选择文件夹", true, 112);
            pickFolder.Location = new Point(left + 204, y);
            pickFolder.Click += OnPickFolder;
            Button clearButton = MakeButton("清除", false, 62);
            clearButton.Location = new Point(left + 324, y);
            clearButton.Click += OnClear;
            Controls.Add(pickImage);
            Controls.Add(pickVideo);
            Controls.Add(pickFolder);
            Controls.Add(clearButton);
            y += 52;

            Controls.Add(new Label
            {
                Text = "显示与播放",
                ForeColor = TextSecondary,
                Font = new Font(Font.FontFamily, 9F, FontStyle.Bold),
                Location = new Point(left, y),
                AutoSize = true
            });
            y += 24;

            Controls.Add(new Label
            {
                Text = "显示方式",
                ForeColor = TextPrimary,
                Location = new Point(left, y + 6),
                AutoSize = true
            });
            _stretchCombo = new ComboBox
            {
                Location = new Point(left + 66, y),
                Size = new Size(right - left - 66, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font(Font.FontFamily, 9F)
            };
            _stretchCombo.Items.Add(new StretchOption("UniformToFill", "填充（铺满屏幕，裁掉超出部分）"));
            _stretchCombo.Items.Add(new StretchOption("Uniform", "适应（完整显示，可能留边）"));
            _stretchCombo.Items.Add(new StretchOption("Fill", "拉伸（铺满，不保持比例）"));
            // Only real user selections should commit; programmatic sync from the tray
            // menu must not feed back into Commit().
            _stretchCombo.SelectionChangeCommitted += delegate { if (!_loading) Commit(false); };
            _stretchCombo.DropDown += delegate { AppState.Instance.IsUiBusy = true; };
            _stretchCombo.DropDownClosed += delegate { AppState.Instance.IsUiBusy = false; };
            Controls.Add(_stretchCombo);
            y += 32;

            Controls.Add(new Label
            {
                Text = "播放中可随时切换，立即生效；托盘右键亦可切换",
                ForeColor = TextSecondary,
                Font = new Font(Font.FontFamily, 8F),
                Location = new Point(left + 66, y),
                Size = new Size(right - left - 66, 18)
            });
            y += 26;

            Controls.Add(new Label
            {
                Text = "图片轮播间隔",
                ForeColor = TextPrimary,
                Location = new Point(left, y + 5),
                AutoSize = true
            });
            _slideInput = new TextBox
            {
                Location = new Point(left + 108, y),
                Size = new Size(56, 26),
                Text = "6",
                MaxLength = 3,
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Center
            };
            _slideInput.KeyPress += OnSlideKeyPress;
            _slideInput.KeyDown += OnSlideKeyDown;
            _slideInput.Leave += delegate { if (!_loading) { NormalizeSlideInput(); Commit(false); } };
            Controls.Add(_slideInput);

            Button slideUp = new Button
            {
                Text = "▲",
                Location = new Point(left + 168, y),
                Size = new Size(22, 13),
                FlatStyle = FlatStyle.Flat,
                Font = new Font(Font.FontFamily, 6F),
                Cursor = Cursors.Hand
            };
            slideUp.FlatAppearance.BorderSize = 0;
            slideUp.Click += delegate { StepSlideInput(1); };
            Button slideDown = new Button
            {
                Text = "▼",
                Location = new Point(left + 168, y + 13),
                Size = new Size(22, 13),
                FlatStyle = FlatStyle.Flat,
                Font = new Font(Font.FontFamily, 6F),
                Cursor = Cursors.Hand
            };
            slideDown.FlatAppearance.BorderSize = 0;
            slideDown.Click += delegate { StepSlideInput(-1); };
            Controls.Add(slideUp);
            Controls.Add(slideDown);
            Controls.Add(new Label
            {
                Text = "秒（可直接输入 1–600）",
                ForeColor = TextSecondary,
                Location = new Point(left + 196, y + 5),
                AutoSize = true
            });
            y += 38;

            _imageLoopCheck = MakeCheck("图片循环播放", left, y);
            _imageLoopCheck.CheckedChanged += OnOptionChanged;
            _videoLoopCheck = MakeCheck("视频循环播放", left + 140, y);
            _videoLoopCheck.CheckedChanged += OnOptionChanged;
            Controls.Add(_imageLoopCheck);
            Controls.Add(_videoLoopCheck);
            y += 28;

            _muteCheck = MakeCheck("视频静音", left, y);
            _muteCheck.CheckedChanged += OnOptionChanged;
            Controls.Add(_muteCheck);
            y += 28;

            _videoFadeCheck = MakeCheck("视频切换淡入过渡（约 0.35 秒，不黑屏）", left, y);
            _videoFadeCheck.CheckedChanged += OnOptionChanged;
            Controls.Add(_videoFadeCheck);
            y += 32;

            Controls.Add(new Label
            {
                Text = "音量",
                ForeColor = TextPrimary,
                Location = new Point(left, y + 6),
                AutoSize = true
            });
            _volumeSlider = new TrackBar
            {
                Location = new Point(left + 66, y),
                Size = new Size(right - left - 116, 28),
                Minimum = 0,
                Maximum = 100,
                TickFrequency = 10
            };
            _volumeSlider.ValueChanged += OnVolumeChanged;
            Controls.Add(_volumeSlider);
            _volumeText = new Label
            {
                Text = "50",
                ForeColor = TextSecondary,
                Location = new Point(right - 36, y + 6),
                Size = new Size(36, 20),
                TextAlign = ContentAlignment.MiddleRight
            };
            Controls.Add(_volumeText);
            y += 44;

            Controls.Add(new Label
            {
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = BorderSoft,
                Location = new Point(left, y),
                Size = new Size(right - left, 1)
            });
            y += 12;

            _autoStartCheck = MakeCheck("开机自动启动（写入当前用户启动项）", left, y);
            _autoStartCheck.CheckedChanged += OnAutoStartChanged;
            Controls.Add(_autoStartCheck);
            y += 28;

            Controls.Add(new Label
            {
                Text = "开机优先播放",
                ForeColor = TextPrimary,
                Location = new Point(left, y + 3),
                AutoSize = true
            });
            _startupFileText = new Label
            {
                Text = "未设置（沿用当前壁纸）",
                ForeColor = TextSecondary,
                Location = new Point(left + 92, y + 3),
                Size = new Size(right - left - 92, 20)
            };
            Controls.Add(_startupFileText);
            y += 24;

            Button pickStartup = MakeButton("选择优先视频", false, 118);
            pickStartup.Location = new Point(left, y);
            pickStartup.Click += OnPickStartupMedia;
            Button clearStartup = MakeButton("清除", false, 62);
            clearStartup.Location = new Point(left + 126, y);
            clearStartup.Click += OnClearStartupMedia;
            Controls.Add(pickStartup);
            Controls.Add(clearStartup);
            y += 40;

            _startupRotateCheck = MakeCheck("开机时轮流播放（该视频所在文件夹按顺序轮播）", left, y);
            _startupRotateCheck.CheckedChanged += OnOptionChanged;
            Controls.Add(_startupRotateCheck);
            y += 28;

            _startMinimizedCheck = MakeCheck("启动后静默驻留托盘（仅从托盘点击显示界面）", left, y);
            _startMinimizedCheck.CheckedChanged += OnOptionChanged;
            Controls.Add(_startMinimizedCheck);
            y += 28;

            Controls.Add(new Label
            {
                Text = "快捷键切换静态壁纸（不使用 Win+D）",
                ForeColor = TextSecondary,
                Font = new Font(Font.FontFamily, 9F, FontStyle.Bold),
                Location = new Point(left, y),
                AutoSize = true
            });
            y += 22;

            _desktopImageCheck = MakeCheck("启用快捷键切换：换成指定图片，再按一次从原位置继续视频", left, y);
            _desktopImageCheck.CheckedChanged += OnOptionChanged;
            Controls.Add(_desktopImageCheck);
            y += 28;

            Button pickDesktopImage = MakeButton("选择图片", false, 90);
            pickDesktopImage.Location = new Point(left, y);
            pickDesktopImage.Click += OnPickDesktopImage;
            Button clearDesktopImage = MakeButton("清除", false, 62);
            clearDesktopImage.Location = new Point(left + 96, y);
            clearDesktopImage.Click += OnClearDesktopImage;
            _desktopImageText = new Label
            {
                Text = "未设置",
                ForeColor = TextSecondary,
                Location = new Point(left + 166, y + 6),
                Size = new Size(right - left - 166, 20)
            };
            Controls.Add(pickDesktopImage);
            Controls.Add(clearDesktopImage);
            Controls.Add(_desktopImageText);
            y += 38;

            Button captureHotkey = MakeButton("设置快捷键", false, 100);
            captureHotkey.Location = new Point(left, y);
            captureHotkey.Click += OnCaptureHotkey;
            _hotkeyText = new Label
            {
                Text = "Ctrl+Alt+D",
                ForeColor = TextPrimary,
                Font = new Font(Font.FontFamily, 9F, FontStyle.Bold),
                Location = new Point(left + 108, y + 8),
                Size = new Size(150, 20)
            };
            Button resetHotkey = MakeButton("恢复默认", false, 88);
            resetHotkey.Location = new Point(left + 266, y);
            resetHotkey.Click += OnResetHotkey;
            Controls.Add(captureHotkey);
            Controls.Add(_hotkeyText);
            Controls.Add(resetHotkey);
            y += 38;

            Controls.Add(new Label
            {
                Text = "快捷键全局生效，不需显示桌面；仅对视频壁纸生效，暂停并保留进度，恢复零延迟",
                ForeColor = TextSecondary,
                Font = new Font(Font.FontFamily, 8F),
                Location = new Point(left, y),
                Size = new Size(right - left, 18)
            });
            y += 26;

            _statusText = new Label
            {
                Text = "准备就绪",
                ForeColor = TextSecondary,
                Location = new Point(left, y),
                Size = new Size(right - left, 20)
            };
            Controls.Add(_statusText);
            y += 26;

            _nextButton = MakeButton("下一个", false, 80);
            _nextButton.Location = new Point(right - 290, y);
            _nextButton.Click += delegate { State.NextWallpaper(); RefreshPauseButton(); };
            _pauseButton = MakeButton("暂停播放", false, 90);
            _pauseButton.Location = new Point(right - 200, y);
            _pauseButton.Click += OnTogglePause;
            Button hideButton = MakeButton("隐藏到托盘", true, 98);
            hideButton.Location = new Point(right - 98, y);
            hideButton.Click += delegate { Hide(); };
            Controls.Add(_nextButton);
            Controls.Add(_pauseButton);
            Controls.Add(hideButton);

            _loading = true;
            LoadSettingsToUI();
            _loading = false;
            UpdateFileInfo();
        }

        private sealed class StretchOption
        {
            public readonly string Value;
            public StretchOption(string value, string label) { Value = value; Text = label; }
            public override string ToString() { return Text; }
            public string Text;
        }

        private static Button MakeButton(string text, bool primary, int width)
        {
            Button btn = new Button
            {
                Text = text,
                Size = new Size(width, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Accent : Color.White,
                ForeColor = primary ? Color.White : TextPrimary,
                Font = new Font("Microsoft YaHei UI", 9F, primary ? FontStyle.Bold : FontStyle.Regular),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            btn.FlatAppearance.BorderSize = primary ? 0 : 1;
            btn.FlatAppearance.BorderColor = primary ? Accent : BorderDrop;
            btn.FlatAppearance.MouseOverBackColor = primary ? AccentHover : Color.FromArgb(0xF1, 0xF5, 0xF9);
            return btn;
        }

        private static CheckBox MakeCheck(string text, int x, int y)
        {
            return new CheckBox
            {
                Text = text,
                ForeColor = TextPrimary,
                Location = new Point(x, y),
                AutoSize = true
            };
        }

        private void LoadSettingsToUI()
        {
            Settings s = State.Config;
            _currentPath = s.Path;
            _folderMode = s.FolderMode;
            _slideInput.Text = s.SlideSeconds.ToString();
            for (int i = 0; i < _stretchCombo.Items.Count; i++)
            {
                if (((StretchOption)_stretchCombo.Items[i]).Value == s.Stretch)
                {
                    _stretchCombo.SelectedIndex = i;
                    break;
                }
            }
            if (_stretchCombo.SelectedIndex < 0) _stretchCombo.SelectedIndex = 0;
            _imageLoopCheck.Checked = s.ImageLoop;
            _videoLoopCheck.Checked = s.VideoLoop;
            _muteCheck.Checked = s.Muted;
            _videoFadeCheck.Checked = s.VideoFade;
            _volumeSlider.Value = s.Volume;
            _volumeText.Text = s.Volume.ToString();
            _autoStartCheck.Checked = s.AutoStart;
            _startMinimizedCheck.Checked = s.StartMinimizedToTray;
            _startupRotateCheck.Checked = s.StartupRotate;
            _desktopImageCheck.Checked = s.DesktopImageOnShowDesktop;
            _hotkeyText.Text = s.DesktopImageHotkey;
            UpdateStartupInfo();
            UpdateDesktopImageInfo();
            RefreshPauseButton();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _loading = true;
            _autoStartCheck.Checked = State.Config.AutoStart;
            _loading = false;
            RefreshPauseButton();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!State.IsExiting)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }

        private void OnPickImage(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择本地图片";
                dlg.Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff;*.ico|所有文件|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK) ApplyNewPath(dlg.FileName, false);
            }
        }

        private void OnPickVideo(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择本地视频";
                dlg.Filter = "视频文件|*.mp4;*.m4v;*.wmv;*.avi;*.mkv;*.mov;*.webm;*.mpg;*.mpeg;*.flv;*.ts|所有文件|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK) ApplyNewPath(dlg.FileName, false);
            }
        }

        private void OnPickFolder(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择包含图片或视频的文件夹（将按顺序轮流播放）";
                dlg.ShowNewFolderButton = false;
                if (dlg.ShowDialog(this) == DialogResult.OK) ApplyNewPath(dlg.SelectedPath, true);
            }
        }

        private void OnClear(object sender, EventArgs e)
        {
            ApplyNewPath("", false);
        }

        private void ApplyNewPath(string path, bool isFolder)
        {
            _currentPath = path ?? "";
            _folderMode = isFolder;
            Commit(true);
            UpdateFileInfo();
        }

        private void Commit(bool reloadMedia)
        {
            if (_loading) return;
            Settings s = State.Config;
            s.Path = _currentPath;
            s.FolderMode = _folderMode;
            s.Stretch = ((StretchOption)_stretchCombo.SelectedItem).Value;
            s.ImageLoop = _imageLoopCheck.Checked;
            s.VideoLoop = _videoLoopCheck.Checked;
            s.Muted = _muteCheck.Checked;
            s.VideoFade = _videoFadeCheck.Checked;
            s.Volume = _volumeSlider.Value;
            s.SlideSeconds = ReadSlideSeconds();
            s.StartMinimizedToTray = _startMinimizedCheck.Checked;
            s.StartupRotate = _startupRotateCheck.Checked;
            s.DesktopImageOnShowDesktop = _desktopImageCheck.Checked;
            s.Save();

            if (reloadMedia)
            {
                bool ok = State.ApplyWallpaper();
                if (string.IsNullOrEmpty(_currentPath))
                    SetStatus("已清除动态壁纸，恢复系统桌面背景");
                else if (ok)
                    SetStatus(_folderMode ? "文件夹轮播已启动" :
                        (Settings.IsImage(_currentPath) ? "图片壁纸已应用" : "视频壁纸已应用"));
                else
                    SetStatus(_folderMode
                        ? "该文件夹内没有支持的图片或视频文件"
                        : "无法加载该文件，请检查路径或格式（视频可能需要安装解码器）");
            }
            else
            {
                State.SetStretch(s.Stretch);
                State.Wallpaper.ApplyAudioSettings(s);
                State.Wallpaper.ApplyDesktopImageSettings(s);
                State.UpdateTrayState();
                SetStatus("设置已保存");
            }
            RefreshPauseButton();
        }

        private void UpdateFileInfo()
        {
            if (string.IsNullOrEmpty(_currentPath))
            {
                _fileTypeText.Text = "未选择壁纸";
                _fileNameText.Text = "选择单个图片/视频，或将文件与文件夹拖到此处";
            }
            else if (_folderMode)
            {
                int count = Settings.GetFolderPlaylist(_currentPath).Length;
                _fileTypeText.Text = "文件夹轮播 · " + count + " 个文件";
                _fileNameText.Text = _currentPath + (count == 0 ? "（无支持的媒体文件）" : "");
            }
            else if (!File.Exists(_currentPath))
            {
                _fileTypeText.Text = "文件不存在";
                _fileNameText.Text = _currentPath;
            }
            else
            {
                _fileTypeText.Text = Settings.IsImage(_currentPath) ? "图片壁纸" : "视频壁纸";
                _fileNameText.Text = Path.GetFileName(_currentPath) + "  —  " + _currentPath;
            }
        }

        public void SetStretch(string value)
        {
            _loading = true;
            for (int i = 0; i < _stretchCombo.Items.Count; i++)
            {
                if (((StretchOption)_stretchCombo.Items[i]).Value == value)
                {
                    _stretchCombo.SelectedIndex = i;
                    break;
                }
            }
            _loading = false;
        }

        public void RefreshMediaInfo(string file)
        {
            if (string.IsNullOrEmpty(_currentPath)) return;
            if (_folderMode && !string.IsNullOrEmpty(file))
            {
                _fileTypeText.Text = "文件夹轮播 · 当前：" + Path.GetFileName(file);
                _fileNameText.Text = _currentPath;
            }
            else
            {
                UpdateFileInfo();
            }
            RefreshPauseButton();
        }

        private void OnOptionChanged(object sender, EventArgs e)
        {
            Commit(false);
        }

        private void OnSlideKeyPress(object sender, KeyPressEventArgs e)
        {
            // Allow digits only (plus Backspace, which is handled as a control char).
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
        }

        private void OnSlideKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            NormalizeSlideInput();
            Commit(false);
            SetStatus("图片轮播间隔已设为 " + _slideInput.Text + " 秒");
        }

        private void StepSlideInput(int delta)
        {
            if (_loading) return;
            int value = ReadSlideSeconds() + delta;
            if (value < 1) value = 1;
            if (value > 600) value = 600;
            _slideInput.Text = value.ToString();
            Commit(false);
        }

        private void NormalizeSlideInput()
        {
            _slideInput.Text = ReadSlideSeconds().ToString();
        }

        private int ReadSlideSeconds()
        {
            int value;
            if (!int.TryParse(_slideInput.Text.Trim(), out value) || value < 1) value = 6;
            if (value > 600) value = 600;
            return value;
        }

        private void OnVolumeChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            _volumeText.Text = _volumeSlider.Value.ToString();
            Commit(false);
        }

        private void OnAutoStartChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            State.SetAutoStart(_autoStartCheck.Checked);
            SetStatus(_autoStartCheck.Checked ? "已启用开机自启" : "已关闭开机自启");
        }

        private void UpdateStartupInfo()
        {
            string path = State.Config.StartupPath;
            if (string.IsNullOrEmpty(path))
                _startupFileText.Text = "未设置（沿用当前壁纸）";
            else if (!File.Exists(path) && !Directory.Exists(path))
                _startupFileText.Text = Path.GetFileName(path) + "（文件不存在）";
            else
                _startupFileText.Text = Path.GetFileName(path);
        }

        private void OnPickStartupMedia(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择开机自启时优先播放的视频或图片";
                dlg.Filter = "视频与图片|*.mp4;*.m4v;*.wmv;*.avi;*.mkv;*.mov;*.webm;*.mpg;*.mpeg;*.flv;*.ts;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|所有文件|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                State.Config.StartupPath = dlg.FileName;
                State.Config.Save();
                UpdateStartupInfo();
                SetStatus("开机优先播放已设为 " + Path.GetFileName(dlg.FileName));
            }
        }

        private void OnClearStartupMedia(object sender, EventArgs e)
        {
            State.Config.StartupPath = "";
            State.Config.Save();
            UpdateStartupInfo();
            SetStatus("已清除开机优先播放，开机时沿用当前壁纸");
        }

        private void OnCaptureHotkey(object sender, EventArgs e)
        {
            _capturingHotkey = true;
            _hotkeyText.Text = "请按下组合键…";
            SetStatus("请按下含 Ctrl / Alt / Shift 的组合键（不支持单独按键或 Win 键），Esc 取消");
        }

        private void OnResetHotkey(object sender, EventArgs e)
        {
            _capturingHotkey = false;
            State.SetDesktopHotkey(HotkeyCombo.DefaultText);
            _hotkeyText.Text = State.Config.DesktopImageHotkey;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_capturingHotkey)
            {
                Keys code = keyData & Keys.KeyCode;
                if (code == Keys.Escape)
                {
                    _capturingHotkey = false;
                    _hotkeyText.Text = State.Config.DesktopImageHotkey;
                    SetStatus("已取消快捷键设置");
                    return true;
                }
                string text = HotkeyCombo.FromKeys(keyData);
                if (text == null) return true;   // lone modifier / unsupported key: keep waiting
                _capturingHotkey = false;
                State.SetDesktopHotkey(text);
                _hotkeyText.Text = State.Config.DesktopImageHotkey;
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void UpdateDesktopImageInfo()
        {
            string path = State.Config.DesktopImagePath;
            if (string.IsNullOrEmpty(path))
                _desktopImageText.Text = "未设置";
            else if (!File.Exists(path))
                _desktopImageText.Text = Path.GetFileName(path) + "（文件不存在）";
            else
                _desktopImageText.Text = Path.GetFileName(path);
        }

        private void OnPickDesktopImage(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择快捷键切换到的静态壁纸图片";
                dlg.Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff;*.ico|所有文件|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                State.Config.DesktopImagePath = dlg.FileName;
                State.Config.Save();
                State.Wallpaper.ApplyDesktopImageSettings(State.Config);
                UpdateDesktopImageInfo();
                SetStatus("快捷键切换图片已设为 " + Path.GetFileName(dlg.FileName));
            }
        }

        private void OnClearDesktopImage(object sender, EventArgs e)
        {
            State.Config.DesktopImagePath = "";
            State.Config.Save();
            State.Wallpaper.ApplyDesktopImageSettings(State.Config);
            UpdateDesktopImageInfo();
            SetStatus("已清除快捷键切换图片");
        }

        private void OnTogglePause(object sender, EventArgs e)
        {
            State.TogglePause();
            RefreshPauseButton();
        }

        private void RefreshPauseButton()
        {
            if (_pauseButton == null || State.Wallpaper == null) return;
            _pauseButton.Enabled = State.Wallpaper.IsVideo;
            _pauseButton.Text = State.Wallpaper.IsPaused ? "继续播放" : "暂停播放";
            _nextButton.Enabled = State.Wallpaper.PlaylistCount > 1;
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            string file = GetFirstSupportedFile(e);
            e.Effect = file != null ? DragDropEffects.Copy : DragDropEffects.None;
            if (file != null) _dropZone.Invalidate();
        }

        private void OnDragLeave(object sender, EventArgs e)
        {
            _dropZone.Invalidate();
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            string[] items = GetDroppedItems(e);
            if (items != null && items.Length > 0)
            {
                if (Directory.Exists(items[0]))
                    ApplyNewPath(items[0], true);
                else
                    ApplyNewPath(items[0], false);
            }
            _dropZone.Invalidate();
        }

        private static string GetFirstSupportedFile(DragEventArgs e)
        {
            string[] items = GetDroppedItems(e);
            if (items == null) return null;
            foreach (string f in items)
            {
                if (Directory.Exists(f) && Settings.GetFolderPlaylist(f).Length > 0) return f;
                if (Settings.IsSupportedMedia(f) && File.Exists(f)) return f;
            }
            return null;
        }

        private static string[] GetDroppedItems(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return null;
            return e.Data.GetData(DataFormats.FileDrop) as string[];
        }

        public void SetStatus(string message)
        {
            if (_statusText != null) _statusText.Text = message;
        }
    }
}
