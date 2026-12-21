using System;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

namespace ShowDesktopOneMonitor
{
    static class Program
    {
        /// <summary>True when this process runs with an administrator token.</summary>
        internal static bool IsRunningElevated()
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }

        /// <summary>
        /// Mutex name for the single-instance guard. The elevated
        /// instance gets a different name so the admin-mode handoff
        /// (non-elevated instance relaunches elevated, then exits) is
        /// not blocked by its own parent holding the mutex.
        /// </summary>
        internal static string SingletonMutexName =>
            @"Local\ShowDesktopOneMonitor.Singleton" +
            (IsRunningElevated() ? ".Elevated" : "");
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

            // One running instance only. A second launch exits quietly
            // instead of registering the same hotkey twice and fighting
            // over the tray icon.
            using var mutex = new Mutex(
                initiallyOwned: true,
                name: SingletonMutexName,
                out bool createdNew);
            if (!createdNew)
                return;

            try
            {
                Application.Run(new MainAppContext());
            }
            catch (Exception ex)
            {
                MainAppContext.LogError(ex, "Fatal startup error");
            }
            finally
            {
                try { mutex.ReleaseMutex(); }
                catch { /* not owned or already released */ }
            }
        }
    }
}
