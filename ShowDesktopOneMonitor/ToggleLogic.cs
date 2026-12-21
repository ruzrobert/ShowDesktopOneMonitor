using System;
using System.Collections.Generic;
using System.Linq;

namespace ShowDesktopOneMonitor
{
    /// <summary>One window at the moment the shortcut was pressed.</summary>
    public readonly record struct WindowSnapshot(IntPtr Handle, bool Minimized);

    public enum ToggleAction
    {
        Minimize,
        Restore,
    }

    /// <summary>
    /// Pure toggle decision. <paramref name="previous"/> is the set of
    /// windows the last press actually minimized (verified minimized
    /// afterwards), not every window that was on screen.
    ///
    /// Restore fires when every one of those windows is still minimized.
    /// That matters because some windows cannot be minimized from this
    /// process at all, for example windows belonging to elevated programs
    /// (UIPI silently ignores ShowWindow). Basing restore on "absolutely
    /// every window on this monitor is minimized" meant one such window
    /// blocked restoring forever; verified live with Discord on the
    /// primary monitor.
    ///
    /// If the user manually restored one of the minimized windows, the
    /// set is no longer all-minimized and the next press minimizes again,
    /// matching native Win+D behavior.
    /// </summary>
    public static class ToggleLogic
    {
        public static ToggleAction Decide(
            IReadOnlyList<WindowSnapshot> current,
            IReadOnlyList<WindowSnapshot>? previous)
        {
            if (current == null || current.Count == 0)
                return ToggleAction.Minimize;

            if (previous == null || previous.Count == 0)
                return ToggleAction.Minimize;

            var previousHandles = new HashSet<IntPtr>(previous.Select(w => w.Handle));
            var previousCurrent = current
                .Where(w => previousHandles.Contains(w.Handle))
                .ToList();

            if (previousCurrent.Count == 0)
                return ToggleAction.Minimize;

            return previousCurrent.All(w => w.Minimized)
                ? ToggleAction.Restore
                : ToggleAction.Minimize;
        }
    }
}
