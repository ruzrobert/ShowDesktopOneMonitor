using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace ShowDesktopOneMonitor
{
    /// <summary>
    /// The opt-in "always run as administrator" mechanism.
    ///
    /// Granting admin once and then launching elevated silently forever
    /// is not something a manifest can do (requireAdministrator prompts
    /// on every single launch). What established apps do instead is
    /// create a scheduled task with "Run with highest privileges" at
    /// logon: creating the task takes one UAC consent, after which
    /// Windows Task Scheduler starts the app elevated at every logon
    /// with no further prompts.
    ///
    /// The per-user Run key must be off while this task exists, or both
    /// a medium-integrity and an elevated instance would try to run.
    /// </summary>
    public static class AdminTaskManager
    {
        public const string TaskName = "ShowDesktopOneMonitor";

        public static IReadOnlyList<string> BuildCreateArguments(string exePath)
        {
            return new[]
            {
                "/Create",
                "/TN", TaskName,
                "/TR", "\"" + exePath + "\"",
                "/SC", "ONLOGON",
                "/RL", "HIGHEST",
                "/IT",
                "/F",
            };
        }

        public static IReadOnlyList<string> BuildDeleteArguments()
        {
            return new[] { "/Delete", "/TN", TaskName, "/F" };
        }

        public static IReadOnlyList<string> BuildQueryArguments()
        {
            return new[] { "/Query", "/TN", TaskName };
        }

        public static bool Create(string exePath) => RunSchtasks(BuildCreateArguments(exePath));

        public static bool Exists() => RunSchtasks(BuildQueryArguments());

        public static bool Delete() => RunSchtasks(BuildDeleteArguments());

        private static bool RunSchtasks(IReadOnlyList<string> arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo("schtasks.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                foreach (string argument in arguments)
                    startInfo.ArgumentList.Add(argument);

                using Process? process = Process.Start(startInfo);
                if (process == null)
                    return false;

                if (!process.WaitForExit(15000))
                {
                    try { process.Kill(); } catch { /* already gone */ }
                    return false;
                }
                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }
    }
}
