using System;
using System.Threading;
using System.Windows.Forms;

namespace ShowDesktopOneMonitor
{
    static class Program
    {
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
                name: @"Local\ShowDesktopOneMonitor.Singleton",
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
