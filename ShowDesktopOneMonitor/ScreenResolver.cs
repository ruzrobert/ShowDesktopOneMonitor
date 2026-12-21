using System;
using System.Collections.Generic;
using System.Drawing;

namespace ShowDesktopOneMonitor
{
    /// <summary>
    /// Pure screen-index logic, kept free of WinForms Screen objects so it can
    /// be unit tested. This is the fix for the IndexOutOfRangeException crash
    /// (upstream issue #22 and the reported screenshot crash): the old code
    /// used Array.IndexOf(Screen.AllScreens, screen) and indexed a cached
    /// array with the result. When the cursor screen was missing from the
    /// cached list (monitor disconnected, display changed), the index was
    /// -1 or stale and the app crashed.
    /// </summary>
    public static class ScreenResolver
    {
        /// <summary>
        /// Returns the index of the screen containing the point, or the
        /// nearest screen if the point is on no screen (for example a
        /// monitor that was just disconnected). Returns -1 only when there
        /// are no screens at all; callers must guard for that.
        /// </summary>
        public static int ResolveIndex(IReadOnlyList<Rectangle> screenBounds, Point point)
        {
            if (screenBounds == null || screenBounds.Count == 0)
                return -1;

            for (int i = 0; i < screenBounds.Count; i++)
            {
                if (screenBounds[i].Contains(point))
                    return i;
            }

            int bestIndex = 0;
            long bestDistance = long.MaxValue;
            for (int i = 0; i < screenBounds.Count; i++)
            {
                long distance = DistanceSquaredToRectangle(screenBounds[i], point);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = i;
                }
            }
            return bestIndex;
        }

        /// <summary>Clamps any index into [0, count-1]. Returns -1 when count is 0.</summary>
        public static int ClampIndex(int index, int count)
        {
            if (count <= 0)
                return -1;
            if (index < 0)
                return 0;
            if (index >= count)
                return count - 1;
            return index;
        }

        private static long DistanceSquaredToRectangle(Rectangle bounds, Point point)
        {
            long dx = 0;
            if (point.X < bounds.Left)
                dx = (long)bounds.Left - point.X;
            else if (point.X > bounds.Right)
                dx = (long)point.X - bounds.Right;

            long dy = 0;
            if (point.Y < bounds.Top)
                dy = (long)bounds.Top - point.Y;
            else if (point.Y > bounds.Bottom)
                dy = (long)point.Y - bounds.Bottom;

            return dx * dx + dy * dy;
        }
    }
}
