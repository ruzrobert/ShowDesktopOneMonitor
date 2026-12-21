using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ShowDesktopOneMonitor
{
    public static class WindowApi
    {
        public static int GetWindowZOrder(IntPtr handle)
        {
            const uint GW_HWNDPREV = 3;
            const uint GW_HWNDLAST = 1;

            IntPtr lowestHwnd = GetWindow(handle, GW_HWNDLAST);
            int z = 0;
            IntPtr hwndTmp = lowestHwnd;

            // Bounded walk: the old version looped until it found the
            // window or hit IntPtr.Zero, with no guard against a malformed
            // window chain.
            while (hwndTmp != IntPtr.Zero && z < 10000)
            {
                if (handle == hwndTmp)
                    return z;

                hwndTmp = GetWindow(hwndTmp, GW_HWNDPREV);
                z++;
            }

            return -1;
        }

        public static uint GetWindowProcessId(IntPtr handle)
        {
            GetWindowThreadProcessId(handle, out uint processId);
            return processId;
        }

        /// <summary>
        /// Gives the desktop window foreground focus on the target screen.
        ///
        /// Upstream issue #17: after the shortcut minimized everything,
        /// Alt+Tab picked the second-most-recent window instead of the
        /// most recent one, because activation still belonged to the
        /// just-minimized window. Activating the desktop (Progman)
        /// makes Alt+Tab behave as if the user had clicked the desktop.
        /// </summary>
        public static bool FocusDesktop(Screen screen)
        {
            IntPtr desktop = FindDesktopWindow(screen);
            if (desktop == IntPtr.Zero)
                return false;

            uint currentThread = GetCurrentThreadId();
            uint desktopThread = GetWindowThreadProcessId(desktop, out _);
            bool activated = false;

            if (desktopThread != 0 && desktopThread != currentThread &&
                AttachThreadInput(currentThread, desktopThread, true))
            {
                try
                {
                    bool foreground = SetForegroundWindow(desktop);
                    bool focused = SetFocus(desktop) == desktop;
                    activated = foreground || focused;
                }
                finally
                {
                    AttachThreadInput(currentThread, desktopThread, false);
                }
            }

            if (activated && GetForegroundWindow() == desktop)
                return true;

            // Fallback: the classic Alt key press resets the foreground
            // lock so SetForegroundWindow is allowed to succeed.
            keybd_event(0x12, 0, 0, 0); // VK_MENU down
            keybd_event(0x12, 0, 2, 0); // VK_MENU up (KEYEVENTF_KEYUP)
            return SetForegroundWindow(desktop);
        }

        private static IntPtr FindDesktopWindow(Screen screen)
        {
            IntPtr progman = FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
                return progman;

            // Per-monitor fallbacks. Windows 11 has one WorkerW behind
            // the icons per monitor and a Shell_SecondaryTrayWnd per
            // extra monitor, so plain FindWindow could pick the wrong
            // monitor's window. Match by rectangle instead.
            IntPtr byRect = FindWindowOnScreen("WorkerW", screen);
            if (byRect != IntPtr.Zero)
                return byRect;

            byRect = FindWindowOnScreen("Shell_SecondaryTrayWnd", screen);
            if (byRect != IntPtr.Zero)
                return byRect;

            return FindWindowOnScreen("Shell_TrayWnd", screen);
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        private static IntPtr FindWindowOnScreen(string className, Screen screen)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((hWnd, lParam) =>
            {
                if (GetClassName(hWnd, classNameBuffer, classNameBuffer.Length) == 0)
                    return true;
                if (!string.Equals(classNameBuffer.ToString(), className,
                        StringComparison.OrdinalIgnoreCase))
                    return true;
                if (!GetWindowRect(hWnd, out RECT rect))
                    return true;

                int centerX = (rect.Left + rect.Right) / 2;
                int centerY = (rect.Top + rect.Bottom) / 2;
                if (screen.Bounds.Contains(centerX, centerY))
                {
                    found = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private static readonly System.Text.StringBuilder classNameBuffer =
            new System.Text.StringBuilder(256);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, int dwFlags, int dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc enumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    }
}
