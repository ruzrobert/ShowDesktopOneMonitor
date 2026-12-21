using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ShowDesktopOneMonitor
{
    [Flags]
    public enum KeyModifiers
    {
        Alt = 0x0001,
        Control = 0x0002,
        Shift = 0x0004,
        Windows = 0x0008,
        NoRepeat = 0x4000,
    }

    /// <summary>An immutable shortcut such as Win+Shift+D or Alt+1.</summary>
    public readonly record struct HotkeyCombo(Keys Key, KeyModifiers Modifiers)
    {
        public string Display
        {
            get
            {
                var parts = new System.Collections.Generic.List<string>();
                if (Modifiers.HasFlag(KeyModifiers.Windows)) parts.Add("Win");
                if (Modifiers.HasFlag(KeyModifiers.Control)) parts.Add("Ctrl");
                if (Modifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
                if (Modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
                parts.Add(KeyName(Key));
                return string.Join("+", parts);
            }
        }

        public static string KeyName(Keys key)
        {
            string name = key.ToString();
            // Keys.D0..Keys.D9 stringify as "D0".."D9"; display them as digits.
            if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
                return name.Substring(1);
            return name;
        }

        public static readonly HotkeyCombo Default =
            new HotkeyCombo(Keys.D, KeyModifiers.Windows | KeyModifiers.Shift);
    }

    /// <summary>
    /// Registers a global shortcut with RegisterHotKey on a hidden
    /// message-only window living on the main UI thread.
    ///
    /// Using RegisterHotKey (instead of a low-level keyboard hook that
    /// tracks modifier state by hand) is part of the fix for upstream
    /// issue #20, where "Win+Shift+D" degraded into plain "Shift+D"
    /// after the screen was locked with Win+L: there is no remembered
    /// modifier state here that can go stale.
    /// </summary>
    public sealed class HotKeyManager : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int WM_APP = 0x8000;
        private const int WM_QUEUE_TOGGLE = WM_APP + 0x21;
        private const int WM_RECOVER = WM_APP + 0x22;

        private readonly HotkeyWindow _window;
        private int _id = 1;
        private HotkeyCombo? _current;
        private bool _registered;

        public event Action? HotKeyPressed;

        public HotkeyCombo? Current => _current;
        public bool IsRegistered => _registered;
        public int LastRegistrationError { get; private set; }

        /// <summary>
        /// Raised on the UI thread after an unlock recovery completes,
        /// so subscribers can reset their own state there too.
        /// </summary>
        public event Action? Recovered;

        public HotKeyManager()
        {
            _window = new HotkeyWindow { Owner = this };
            _window.CreateHandle(new CreateParams());
            _window.Pressed += () => HotKeyPressed?.Invoke();
        }

        /// <summary>
        /// Queues a toggle onto this window's UI thread without blocking
        /// the caller. The Win+D low-level hook calls this: running the
        /// whole toggle (window enumeration) inside the hook callback
        /// risks exceeding Windows' hook dispatch timeout, which makes
        /// the system bypass the hook and leak the Win key-up.
        /// </summary>
        public bool QueueToggleFromHook()
        {
            return PostMessage(_window.Handle, WM_QUEUE_TOGGLE, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>
        /// Queues hotkey re-registration onto the UI thread that owns the
        /// message window. Session-unlock events can arrive on a
        /// thread-pool thread, and RegisterHotKey must be called for the
        /// window on its own thread.
        /// </summary>
        public bool QueueRecover()
        {
            return PostMessage(_window.Handle, WM_RECOVER, IntPtr.Zero, IntPtr.Zero);
        }

        private void HandleQueuedToggle() => HotKeyPressed?.Invoke();

        private void HandleQueuedRecover()
        {
            ReRegister();
            try { Recovered?.Invoke(); }
            catch { /* recovery notification must not break the window proc */ }
        }

        public bool Register(HotkeyCombo combo)
        {
            UnregisterInternal();

            uint modifiers = (uint)(combo.Modifiers | KeyModifiers.NoRepeat);
            _registered = RegisterHotKey(_window.Handle, _id, modifiers, (uint)combo.Key);
            // Remember the desired combo even if registration failed, so
            // an unlock recovery retries the configured shortcut instead
            // of resurrecting a stale previous one.
            _current = combo;
            LastRegistrationError = _registered ? 0 : Marshal.GetLastWin32Error();
            return _registered;
        }

        /// <summary>
        /// Re-registers the current shortcut from scratch. Called after
        /// session unlock, because Windows can drop hotkey registrations
        /// across a secure desktop switch behind the lock screen.
        /// </summary>
        /// <summary>False while the Win+D hook mode owns the shortcut.</summary>
        public bool RegistrationEnabled { get; set; } = true;

        public bool ReRegister()
        {
            if (!RegistrationEnabled || _current == null)
                return false;
            return Register(_current.Value);
        }

        public void Unregister() => UnregisterInternal();

        private void UnregisterInternal()
        {
            if (_registered)
            {
                UnregisterHotKey(_window.Handle, _id);
                _registered = false;
            }
        }

        public void Dispose()
        {
            UnregisterInternal();
            _window.Pressed -= () => { };
            _window.DestroyHandle();
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private sealed class HotkeyWindow : NativeWindow
        {
            public event Action? Pressed;

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_HOTKEY)
                {
                    Pressed?.Invoke();
                    return;
                }
                if (m.Msg == WM_QUEUE_TOGGLE)
                {
                    Owner.HandleQueuedToggle();
                    return;
                }
                if (m.Msg == WM_RECOVER)
                {
                    Owner.HandleQueuedRecover();
                    return;
                }
                base.WndProc(ref m);
            }

            public HotKeyManager Owner { get; set; } = null!;
        }
    }
}
