using System;
using Microsoft.Win32;

namespace ShowDesktopOneMonitor
{
    /// <summary>
    /// "Start with Windows" through the per-user Run key
    /// (HKCU\...\Run). That runs the app in the user's interactive
    /// logon session, needs no administrator rights, and works on
    /// Windows 11 out of the box.
    ///
    /// This replaces the old README instructions (upstream issue #19)
    /// to create a Task Scheduler task with an "At startup" trigger
    /// and "Run with highest privileges". A boot-time, elevated task
    /// is the wrong context for an interactive tray app and fails
    /// silently when misconfigured.
    /// </summary>
    public static class StartupManager
    {
        private const string RunKeyPath =
            @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "ShowDesktopOneMonitor";

        public static bool IsEnabled()
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(ValueName) is string;
        }

        public static void SetEnabled(bool enabled)
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (enabled)
            {
                string exePath = Environment.ProcessPath ?? string.Empty;
                key.SetValue(ValueName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
    }
}
