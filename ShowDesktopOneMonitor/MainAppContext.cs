using FrigoTab;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ShowDesktopOneMonitor
{
    public class MainAppContext : ApplicationContext
    {
        private readonly NotifyIcon _trayIcon;
        private readonly HotKeyManager _hotKeys;
        private readonly WinDHook _winDHook;

        // Previous minimized state keyed by screen device name
        // (for example "\\.\DISPLAY1"), never by numeric index.
        // The old code keyed an array by an index computed once from
        // Screen.AllScreens and crashed with IndexOutOfRangeException
        // when displays changed or the index was -1
        // (upstream issue #22 and the reported screenshot crash).
        private readonly Dictionary<string, List<DesktopWindowID>> _prevByScreen =
            new Dictionary<string, List<DesktopWindowID>>(StringComparer.OrdinalIgnoreCase);

        private AppSettings _settings;
        private bool _disposed;
        private readonly bool _elevatedLaunch;

        public MainAppContext()
        {
            _elevatedLaunch = Environment.GetCommandLineArgs()
                .Any(a => string.Equals(a, "--elevated", StringComparison.OrdinalIgnoreCase));

            _settings = SettingsStore.Load();

            // The registry Run key is the startup truth at launch: the
            // installer can set it before first run while settings.json
            // does not exist yet. Without this sync, the first launch
            // would overwrite the installer's Run value from the default
            // false in settings and silently disable start-with-Windows.
            // In administrator mode the scheduled task owns startup and
            // the Run key stays off, so it is not synced in that mode.
            if (!_settings.RunAsAdministrator)
            {
                try
                {
                    _settings.StartWithWindows = StartupManager.IsEnabled();
                }
                catch
                {
                    // Keep the settings value if the registry cannot be read.
                }
            }

            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            _trayIcon = new NotifyIcon
            {
                Icon = LoadAppIcon(),
                Visible = true,
                Text = "Show Desktop on One Monitor",
            };
            _trayIcon.ContextMenuStrip = BuildTrayMenu();
            _trayIcon.DoubleClick += (s, e) => OpenSettings();

            _hotKeys = new HotKeyManager();
            _hotKeys.HotKeyPressed += ToggleFromCursor;

            // The hook posts the toggle to the UI thread instead of
            // running it inline; the direct event subscription stays as
            // a safety net for non-queued invocations.
            _winDHook = new WinDHook(() => _hotKeys.QueueToggleFromHook());
            _winDHook.Triggered += ToggleFromCursor;

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;

            ApplySettings(_settings, showErrors: true);

            // Administrator mode startup handoff: a non-elevated launch
            // (double-click or Run key leftovers) relaunches elevated
            // once; the elevated instance creates/refreshes the logon
            // task and runs from then on. Declined UAC reverts the
            // setting instead of looping prompts at every launch.
            if (_settings.RunAsAdministrator && !Program.IsRunningElevated())
            {
                if (TryRelaunchElevated())
                {
                    _trayIcon.Visible = false;
                    Application.Exit();
                }
                else
                {
                    _settings.RunAsAdministrator = false;
                    try
                    {
                        SettingsStore.Save(_settings);
                        StartupManager.SetEnabled(_settings.StartWithWindows);
                    }
                    catch (Exception ex)
                    {
                        LogError(ex, "Reverting administrator mode after declined UAC");
                    }
                    ShowTrayBalloon(
                        "Administrator mode needs your permission (UAC). It was turned back off.",
                        ToolTipIcon.Warning);
                }
            }

            if (_elevatedLaunch && !_settings.UseWinDOverride)
            {
                // The non-elevated parent may still hold the hotkey for a
                // moment during handoff. Retry registration on the UI
                // thread shortly after startup.
                Task.Delay(1500).ContinueWith(_ =>
                {
                    try { _hotKeys.QueueRecover(); }
                    catch { /* instance may have exited already */ }
                });
            }
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                Icon? icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null)
                    return icon;
            }
            catch
            {
                // Fall through to the generic icon.
            }
            return SystemIcons.Application;
        }

        private ContextMenuStrip BuildTrayMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Show desktop on current monitor", null, (s, e) => ToggleFromCursor());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Settings...", null, (s, e) => OpenSettings());
            var startupItem = new ToolStripMenuItem("Start with Windows")
            {
                CheckOnClick = true,
                Checked = _settings.StartWithWindows,
            };
            startupItem.Click += (s, e) =>
            {
                if (_settings.RunAsAdministrator)
                {
                    // The scheduled task owns startup in this mode. The
                    // Run key must stay off or two instances would run.
                    startupItem.Checked = true;
                    ShowTrayBalloon(
                        "Startup is handled by the administrator logon task. " +
                        "Turn off \"Always run as administrator\" in Settings to change this.",
                        ToolTipIcon.Info);
                    return;
                }

                try
                {
                    bool enabled = startupItem.Checked;
                    StartupManager.SetEnabled(enabled);
                    _settings.StartWithWindows = enabled;
                    SettingsStore.Save(_settings);
                }
                catch (Exception ex)
                {
                    LogError(ex, "Changing the Start with Windows setting");
                    startupItem.Checked = StartupManager.IsEnabled();
                }
            };
            menu.Items.Add(startupItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) =>
            {
                _trayIcon.Visible = false;
                Application.Exit();
            });
            return menu;
        }

        private void OpenSettings()
        {
            using var form = new SettingsForm(_settings);
            if (form.ShowDialog() == DialogResult.OK && form.ResultSettings != null)
                ApplySettings(form.ResultSettings, showErrors: true);
        }

        private void ApplySettings(AppSettings settings, bool showErrors)
        {
            bool wasAdminMode = _settings.RunAsAdministrator;
            bool nowAdminMode = settings.RunAsAdministrator;

            _settings = settings;
            if (nowAdminMode)
                _settings.StartWithWindows = true;

            try
            {
                SettingsStore.Save(_settings);
            }
            catch (Exception ex)
            {
                LogError(ex, "Saving settings");
            }

            try
            {
                if (nowAdminMode)
                {
                    // The scheduled task owns startup in this mode; the
                    // Run key stays off so only one instance starts.
                    StartupManager.SetEnabled(false);

                    if (Program.IsRunningElevated())
                    {
                        string exePath = Environment.ProcessPath ?? string.Empty;
                        if (exePath.Length > 0 && !AdminTaskManager.Create(exePath))
                        {
                            LogError(new InvalidOperationException(
                                "schtasks could not create the administrator logon task."),
                                "Creating the administrator logon task");
                        }
                    }
                    else if (!wasAdminMode)
                    {
                        // Just enabled from Settings in a non-elevated
                        // instance: relaunch elevated (one UAC consent).
                        // The elevated instance creates the task.
                        if (TryRelaunchElevated())
                        {
                            BeginExitToRelaunch();
                            return;
                        }

                        _settings.RunAsAdministrator = false;
                        SettingsStore.Save(_settings);
                        StartupManager.SetEnabled(_settings.StartWithWindows);
                        if (showErrors)
                        {
                            ShowTrayBalloon(
                                "Administrator mode needs your permission (UAC). It was turned back off.",
                                ToolTipIcon.Warning);
                        }
                    }
                    // wasAdminMode && nowAdminMode && not elevated is the
                    // plain startup path; the constructor relaunches.
                }
                else if (wasAdminMode)
                {
                    if (!AdminTaskManager.Delete())
                    {
                        LogError(new InvalidOperationException(
                            "schtasks could not delete the administrator logon task."),
                            "Deleting the administrator logon task");
                    }
                    StartupManager.SetEnabled(_settings.StartWithWindows);
                    if (showErrors && Program.IsRunningElevated())
                    {
                        ShowTrayBalloon(
                            "Administrator mode is off. Restart the app to run without administrator rights.",
                            ToolTipIcon.Info);
                    }
                }
                else
                {
                    StartupManager.SetEnabled(_settings.StartWithWindows);
                }
            }
            catch (Exception ex)
            {
                LogError(ex, "Updating the startup / administrator settings");
            }

            _hotKeys.RegistrationEnabled = !_settings.UseWinDOverride;

            if (_settings.UseWinDOverride)
            {
                _hotKeys.Unregister();
                if (!_winDHook.IsInstalled && !_winDHook.Install())
                {
                    LogError(new InvalidOperationException("Win+D override hook could not be installed."),
                        "Installing the Win+D hook");
                    if (showErrors)
                        ShowTrayBalloon("Win+D override could not be enabled. See Settings.",
                            ToolTipIcon.Warning);
                }
            }
            else
            {
                _winDHook.Uninstall();
                _winDHook.ResetState();
                bool registered = _hotKeys.Register(_settings.Combo);
                if (!registered && showErrors)
                {
                    ShowTrayBalloon(
                        $"The shortcut {_settings.Combo.Display} is already in use by another app.",
                        ToolTipIcon.Warning);
                    LogError(new InvalidOperationException(
                        $"RegisterHotKey failed with Win32 error {_hotKeys.LastRegistrationError}."),
                        "Registering the shortcut");
                }
            }
        }

        private bool TryRelaunchElevated()
        {
            try
            {
                string? exePath = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exePath))
                    return false;

                var startInfo = new ProcessStartInfo(exePath)
                {
                    Arguments = "--elevated",
                    Verb = "runas",
                    UseShellExecute = true,
                };
                using Process? process = Process.Start(startInfo);
                return process != null;
            }
            catch
            {
                // UAC declined or unavailable: caller reverts the setting.
                return false;
            }
        }

        private void BeginExitToRelaunch()
        {
            _trayIcon.Visible = false;
            Application.Exit();
        }

        private void ToggleFromCursor()
        {
            try
            {
                ToggleFromCursorCore();
            }
            catch (Exception ex)
            {
                // One bad window or a display that changed mid-toggle
                // must never take the tray app down (issue #22).
                LogError(ex, "Toggling the desktop");
            }
        }

        private void ToggleFromCursorCore()
        {
            // Always read the live screen list. Never cache indexes.
            Screen[] screens = Screen.AllScreens;
            if (screens.Length == 0)
                return;

            Point cursor = Cursor.Position;
            Rectangle[] bounds = screens.Select(s => s.Bounds).ToArray();
            int index = ScreenResolver.ClampIndex(
                ScreenResolver.ResolveIndex(bounds, cursor), screens.Length);
            if (index < 0)
                return;

            Screen screen = screens[index];

            List<WindowHandle> windows = GetWindowsOnScreen(screen);
            List<DesktopWindowID> current = windows.Select(h => new DesktopWindowID(h)).ToList();

            _prevByScreen.TryGetValue(screen.DeviceName, out List<DesktopWindowID>? previous);

            ToggleAction action = ToggleLogic.Decide(
                current.Select(w => w.ToSnapshot()).ToList(),
                previous?.Select(w => w.ToSnapshot()).ToList());

            LogToggle(
                $"screen={screen.DeviceName} action={action} " +
                $"current=[{string.Join(",", current.Select(w => $"{w.WindowHandle:X}/{(w.WindowStyle == WindowStyles.Minimize ? "min" : "vis")}"))}] " +
                $"previous={(previous == null ? "null" : "[" + string.Join(",", previous.Select(w => $"{w.WindowHandle:X}")) + "]")}");

            if (action == ToggleAction.Restore && previous != null)
            {
                RestoreWindows(previous);
                _prevByScreen.Remove(screen.DeviceName);

                // Hand activation back to the topmost restored window.
                try
                {
                    foreach (DesktopWindowID window in previous)
                    {
                        if (window.SourceHandleObj.IsValidWindow())
                        {
                            window.SourceHandleObj.SetForeground();
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogError(ex, "Focusing the restored window");
                }
            }
            else
            {
                MinimizeWindows(current);

                // Remember only the windows that actually minimized.
                // Some windows refuse minimization from this process
                // (elevated apps under UIPI, modal owners); basing the
                // next toggle on those would block restore forever.
                Thread.Sleep(75);
                var minimizedNow = current
                    .Where(w =>
                    {
                        try
                        {
                            return w.SourceHandleObj.IsValidWindow() &&
                                   w.SourceHandleObj.IsMinimizedWindow();
                        }
                        catch
                        {
                            return false;
                        }
                    })
                    .ToList();

                if (minimizedNow.Count > 0)
                    _prevByScreen[screen.DeviceName] = minimizedNow;
                else
                    _prevByScreen.Remove(screen.DeviceName);

                // Issue #17: hand activation to the desktop so the next
                // Alt+Tab starts from the desktop, most-recent-first.
                try { WindowApi.FocusDesktop(screen); }
                catch (Exception ex) { LogError(ex, "Focusing the desktop"); }
            }
        }

        private List<WindowHandle> GetWindowsOnScreen(Screen screen)
        {
            var finder = new WindowFinder();
            uint ownProcessId = (uint)Environment.ProcessId;
            var result = new List<WindowHandle>();

            foreach (WindowHandle handle in finder.Windows)
            {
                try
                {
                    if (!handle.IsValidWindow())
                        continue;

                    // Never minimize our own settings window or tray host.
                    if (WindowApi.GetWindowProcessId(handle.GetHandle()) == ownProcessId)
                        continue;

                    Screen windowScreen = handle.GetScreen();
                    if (windowScreen.Equals(screen))
                    {
                        result.Add(handle);
                    }
                }
                catch
                {
                    // A window can vanish between enumeration and query.
                    // Skip it instead of failing the whole toggle.
                    continue;
                }
            }

            return result;
        }

        private void MinimizeWindows(List<DesktopWindowID> windows)
        {
            // Z-order first, so restore can replay them in reverse.
            var ordered = windows
                .Select(w => new { Window = w, ZOrder = WindowApi.GetWindowZOrder(w.WindowHandle) })
                .OrderByDescending(x => x.ZOrder)
                .Select(x => x.Window)
                .ToList();

            foreach (DesktopWindowID window in ordered)
            {
                try
                {
                    if (window.WindowStyle == WindowStyles.Visible)
                        window.SourceHandleObj.SetMinimizeWindow();
                }
                catch (Exception ex)
                {
                    LogError(ex, "Minimizing a window");
                }
            }
        }

        private void RestoreWindows(List<DesktopWindowID> previous)
        {
            foreach (DesktopWindowID window in previous.AsEnumerable().Reverse())
            {
                try
                {
                    if (window.SourceHandleObj.IsValidWindow() &&
                        window.SourceHandleObj.IsMinimizedWindow())
                    {
                        window.SourceHandleObj.SetRestoreWindow();
                    }
                }
                catch (Exception ex)
                {
                    LogError(ex, "Restoring a window");
                }
            }
        }

        private void OnDisplaySettingsChanged(object? sender, EventArgs e)
        {
            // Drop snapshots for monitors that no longer exist.
            var liveNames = new HashSet<string>(
                Screen.AllScreens.Select(s => s.DeviceName),
                StringComparer.OrdinalIgnoreCase);

            foreach (string key in _prevByScreen.Keys.ToList())
            {
                if (!liveNames.Contains(key))
                    _prevByScreen.Remove(key);
            }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            // Upstream issue #20: Win+L lock/unlock broke the shortcut
            // (plain Shift+D started firing). On unlock, reset any
            // remembered key state and re-register the hotkey, because
            // registrations made on the pre-lock desktop cannot be
            // trusted afterwards.
            //
            // This event can arrive on a thread-pool thread, and there
            // is no reliable SynchronizationContext to capture in the
            // ApplicationContext constructor (the WinForms one is only
            // installed once the message loop starts). So re-register by
            // posting a message to the hotkey window, which runs on the
            // UI thread that owns it.
            if (e.Reason != SessionSwitchReason.SessionUnlock)
                return;

            Task.Delay(500).ContinueWith(_ =>
            {
                try
                {
                    _winDHook.ResetState();
                    _hotKeys.QueueRecover();
                }
                catch (Exception ex)
                {
                    LogError(ex, "Recovering the shortcut after unlock");
                }
            });
        }

        private void ShowTrayBalloon(string text, ToolTipIcon icon)
        {
            try
            {
                _trayIcon.BalloonTipTitle = "Show Desktop on One Monitor";
                _trayIcon.BalloonTipText = text;
                _trayIcon.BalloonTipIcon = icon;
                _trayIcon.ShowBalloonTip(4000);
            }
            catch
            {
                // Balloons are best-effort only.
            }
        }

        private static void LogToggle(string message)
        {
            // Diagnostic toggle trace, only when SDOM_DEBUG=1 is set in
            // the environment before launch. Off by default.
            if (Environment.GetEnvironmentVariable("SDOM_DEBUG") != "1")
                return;
            try
            {
                string path = Path.Combine(SettingsStore.DefaultDirectory, "toggle.log");
                Directory.CreateDirectory(SettingsStore.DefaultDirectory);
                File.AppendAllText(path,
                    $"[{DateTime.Now:HH:mm:ss.fff}] {message}{Environment.NewLine}");
            }
            catch
            {
                // Diagnostics must never break the toggle itself.
            }
        }

        internal static void LogError(Exception ex, string context)
        {
            try
            {
                string directory = SettingsStore.DefaultDirectory;
                Directory.CreateDirectory(directory);
                string line =
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}: {ex}{Environment.NewLine}";
                File.AppendAllText(SettingsStore.LogFilePath, line);
            }
            catch
            {
                // Logging must never crash the app either.
            }
        }

        private void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            LogError(e.Exception, "Unhandled UI exception");
            MessageBox.Show(
                "Show Desktop on One Monitor ran into a problem and kept running.\n\n" +
                "The full error was written to:\n" + SettingsStore.LogFilePath,
                "Show Desktop on One Monitor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
                LogError(ex, "Unhandled exception");
        }

        protected override void Dispose(bool disposing)
        {
            if (_disposed)
                return;
            _disposed = true;

            if (disposing)
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                SystemEvents.SessionSwitch -= OnSessionSwitch;
                Application.ThreadException -= OnThreadException;
                AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;

                _hotKeys.HotKeyPressed -= ToggleFromCursor;
                _winDHook.Triggered -= ToggleFromCursor;

                _hotKeys.Dispose();
                _winDHook.Dispose();
                _trayIcon.ContextMenuStrip?.Dispose();
                _trayIcon.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>Stable identity snapshot of one window on one monitor.</summary>
    public class DesktopWindowID : IEquatable<DesktopWindowID>
    {
        public WindowHandle SourceHandleObj;
        public IntPtr WindowHandle = IntPtr.Zero;
        public WindowStyles WindowStyle = WindowStyles.Disabled;

        public DesktopWindowID(WindowHandle sourceHandleObj)
        {
            SourceHandleObj = sourceHandleObj;
            WindowHandle = sourceHandleObj.GetHandle();

            WindowStyle = WindowStyles.Disabled;
            try
            {
                WindowStyles style = sourceHandleObj.GetWindowStyles();
                if (style.HasFlag(WindowStyles.Minimize))
                    WindowStyle = WindowStyles.Minimize;
                else if (style.HasFlag(WindowStyles.Visible))
                    WindowStyle = WindowStyles.Visible;
            }
            catch
            {
                WindowStyle = WindowStyles.Disabled;
            }
        }

        public WindowSnapshot ToSnapshot() =>
            new WindowSnapshot(WindowHandle, WindowStyle == WindowStyles.Minimize);

        public bool Equals(DesktopWindowID? other) =>
            other != null && WindowHandle == other.WindowHandle;

        public override bool Equals(object? obj) => Equals(obj as DesktopWindowID);

        public override int GetHashCode() => WindowHandle.GetHashCode();

        public static bool operator ==(DesktopWindowID? obj1, DesktopWindowID? obj2)
        {
            if (ReferenceEquals(obj1, null))
                return ReferenceEquals(obj2, null);
            return obj1.Equals(obj2);
        }

        public static bool operator !=(DesktopWindowID? obj1, DesktopWindowID? obj2) => !(obj1 == obj2);
    }
}
