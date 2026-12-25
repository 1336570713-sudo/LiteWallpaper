using System;
using System.Windows.Forms;

namespace LiteWallpaper
{
    /// <summary>A global hotkey combination, in RegisterHotKey terms.</summary>
    internal struct HotkeyCombo
    {
        public const uint ModAlt = 0x0001;
        public const uint ModControl = 0x0002;
        public const uint ModShift = 0x0004;
        public const uint ModNorepeat = 0x4000;   // Windows 7+ : no auto-repeat while held

        public uint Modifiers;
        public uint VirtualKey;
        public string Text;

        public const string DefaultText = "Ctrl+Alt+D";

        public static HotkeyCombo Default
        {
            get
            {
                HotkeyCombo c;
                TryParse(DefaultText, out c);
                return c;
            }
        }

        /// <summary>Parses "Ctrl+Alt+D" style text. Win-key combinations are not accepted.</summary>
        public static bool TryParse(string text, out HotkeyCombo combo)
        {
            combo = new HotkeyCombo();
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.Split('+');
            uint mods = 0;
            string keyName = null;
            foreach (string raw in parts)
            {
                string p = raw.Trim();
                if (p.Length == 0) return false;
                switch (p.ToUpperInvariant())
                {
                    case "CTRL":
                    case "CONTROL":
                        mods |= ModControl; break;
                    case "ALT":
                        mods |= ModAlt; break;
                    case "SHIFT":
                        mods |= ModShift; break;
                    default:
                        if (keyName != null) return false;
                        keyName = p; break;
                }
            }
            if (mods == 0 || keyName == null) return false;

            Keys k;
            try { k = (Keys)Enum.Parse(typeof(Keys), keyName, true); }
            catch { return false; }
            Keys code = k & Keys.KeyCode;
            if (!IsValidKey(code)) return false;

            combo.Modifiers = mods | ModNorepeat;
            combo.VirtualKey = (uint)code;
            combo.Text = MakeText(mods, code);
            return true;
        }

        /// <summary>Builds display text from a WinForms KeyData value (used by the capture box).</summary>
        public static string FromKeys(Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            Keys mods = keyData & Keys.Modifiers;
            if (!IsValidKey(code)) return null;
            uint m = 0;
            if ((mods & Keys.Control) != 0) m |= ModControl;
            if ((mods & Keys.Alt) != 0) m |= ModAlt;
            if ((mods & Keys.Shift) != 0) m |= ModShift;
            if (m == 0) return null;
            return MakeText(m, code);
        }

        private static string MakeText(uint mods, Keys code)
        {
            string s = "";
            if ((mods & ModControl) != 0) s += "Ctrl+";
            if ((mods & ModAlt) != 0) s += "Alt+";
            if ((mods & ModShift) != 0) s += "Shift+";
            return s + code.ToString();
        }

        private static bool IsValidKey(Keys code)
        {
            int vk = (int)code;
            if (vk < 0x08 || vk > 0xFE) return false;
            switch (vk)
            {
                case 0x10: case 0x11: case 0x12:                 // Shift / Ctrl / Alt
                case 0x13:                                        // Pause
                case 0x14:                                        // CapsLock
                case 0x2C:                                        // PrintScreen
                case 0x5B: case 0x5C:                            // LWin / RWin
                case 0x90: case 0x91:                            // NumLock / ScrollLock
                case 0xA0: case 0xA1: case 0xA2:                 // L/R Shift, L Control
                case 0xA3: case 0xA4: case 0xA5:                 // R Control, L/R Alt
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Global hotkey listener. A message-only NativeWindow receives WM_HOTKEY, so it
    /// does not depend on the wallpaper window, foreground changes, or Win+D. Nothing
    /// here changes Z order or focus, so menus and dropdowns are never disturbed.
    /// </summary>
    internal sealed class DesktopSwitch : IDisposable
    {
        private const int WmHotkey = 0x0312;
        private const int HotkeyId = 0x4C57;          // "LW"
        private static readonly IntPtr HwndMessage = new IntPtr(-3);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly Action _onToggle;
        private HotkeyWindow _window;
        private HotkeyCombo _combo;
        private HotkeyCombo _working;      // last combination that registered successfully
        private bool _hasWorking;
        private bool _registered;
        private bool _disposed;

        public DesktopSwitch(Action onToggle, string combo)
        {
            _onToggle = onToggle;
            _window = new HotkeyWindow(OnHotkey);
            _window.Create();
            SetHotkey(combo);
        }

        public bool IsRegistered { get { return _registered; } }
        public string Hotkey { get { return _combo.Text; } }

        /// <summary>
        /// Re-registers with a new combination. Returns the combination actually in
        /// effect (the previous working one if the new one is owned by another app),
        /// or null when nothing could be registered.
        /// </summary>
        public string SetHotkey(string combo)
        {
            if (_disposed || _window == null) return null;
            Unregister();
            HotkeyCombo c;
            if (!HotkeyCombo.TryParse(combo, out c)) c = HotkeyCombo.Default;
            if (TryRegister(c))
            {
                _working = c;
                _hasWorking = true;
                return c.Text;
            }
            if (_hasWorking && TryRegister(_working)) return _working.Text;
            return null;
        }

        private bool TryRegister(HotkeyCombo c)
        {
            _combo = c;
            _registered = RegisterHotKey(_window.Handle, HotkeyId, c.Modifiers, c.VirtualKey);
            if (!_registered && (c.Modifiers & HotkeyCombo.ModNorepeat) != 0)
            {
                // Very old Windows builds reject MOD_NOREPEAT; retry without it.
                c.Modifiers &= ~HotkeyCombo.ModNorepeat;
                _combo = c;
                _registered = RegisterHotKey(_window.Handle, HotkeyId, c.Modifiers, c.VirtualKey);
            }
            return _registered;
        }

        private void Unregister()
        {
            if (_registered && _window != null)
            {
                try { UnregisterHotKey(_window.Handle, HotkeyId); } catch { }
                _registered = false;
            }
        }

        private void OnHotkey()
        {
            Action handler = _onToggle;
            if (handler != null) handler();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Unregister();
            if (_window != null)
            {
                try { _window.DestroyHandle(); } catch { }
                _window = null;
            }
        }

        private sealed class HotkeyWindow : NativeWindow
        {
            private readonly Action _onHotkey;

            public HotkeyWindow(Action onHotkey) { _onHotkey = onHotkey; }

            public void Create()
            {
                CreateParams cp = new CreateParams();
                cp.Caption = "LiteWallpaper.HotkeySink";
                cp.Parent = HwndMessage;
                CreateHandle(cp);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId)
                {
                    Action handler = _onHotkey;
                    if (handler != null) handler();
                    return;
                }
                base.WndProc(ref m);
            }
        }
    }
}
