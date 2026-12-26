using System.Numerics;
using System.Runtime.InteropServices;

namespace Moss.Windows;

internal static class Ledges
{
    private const uint ExtendedFrameBounds = 9, Cloaked = 14;
    private const int ExtendedStyle = -20;
    private const int Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;

    // Take a single front-to-back snapshot when a perch is requested. No
    // titles, application names, screenshots or persistent event hooks.
    public static Vector2? Find(Rectangle area, Vector2 from, float scale)
    {
        List<(Rectangle Bounds, bool Perch)> windows = [];
        bool complete = EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || IsIconic(window)) return true;
            var style = GetWindowLongPtrW(window, ExtendedStyle);
            if ((style & Transparent) != 0) return true;
            if (DwmGetWindowAttribute(window, Cloaked, out int cloaked, 4) == 0 && cloaked != 0)
                return true;
            if (DwmGetWindowAttribute(window, ExtendedFrameBounds, out Rect frame, 16) != 0 &&
                !GetWindowRect(window, out frame)) return true;
            var box = Rectangle.FromLTRB(frame.Left, frame.Top, frame.Right, frame.Bottom);
            if (!box.IntersectsWith(area) || IsShell(window)) return true;

            GetWindowThreadProcessId(window, out uint pid);
            bool perch = pid != Environment.ProcessId && !IsZoomed(window) &&
                (style & (ToolWindow | NoActivate)) == 0 && box.Height >= 50 && box.Width >= 80;
            windows.Add((box, perch));
            return true;
        }, 0);
        return complete ? Select(area, from, scale, windows) : null;
    }

    internal static Vector2? Select(Rectangle area, Vector2 from, float scale,
        IReadOnlyList<(Rectangle Bounds, bool Perch)> windows)
    {
        float half = 63 * scale, headroom = 121 * scale;
        float best = float.PositiveInfinity;
        Vector2? selected = null;
        List<Rectangle> blockers = [];
        for (int i = 0; i < windows.Count; ++i)
        {
            var (bounds, perch) = windows[i];
            float y = bounds.Top - 6 * scale;
            if (!perch || y - headroom < area.Top || bounds.Top >= area.Bottom) continue;

            // Even a window we cannot sit on can hide another window's edge.
            // Exclude the whole silhouette above the feet, then merge the
            // blockers in horizontal order to find contiguous clear spans.
            blockers.Clear();
            for (int j = 0; j < i; ++j)
            {
                var other = windows[j].Bounds;
                if (other.Top < bounds.Top + 2 * scale && other.Bottom > y - headroom)
                    blockers.Add(other);
            }
            blockers.Sort(static (a, b) => a.Left.CompareTo(b.Left));
            int left = Math.Max(area.Left, bounds.Left), right = Math.Min(area.Right, bounds.Right);
            foreach (var blocker in blockers)
            {
                if (blocker.Left >= right) break;
                Consider(left, blocker.Left, y);
                left = Math.Max(left, blocker.Right);
            }
            Consider(left, right, y);
        }
        return selected;

        void Consider(float left, float right, float y)
        {
            if (right - left < 2 * half) return;
            float x = Math.Clamp(from.X, left + half, right - half);
            // Sit a little way in from the nearest corner of a broad ledge.
            x += ((left + right) * .5f - x) * .22f;
            Vector2 candidate = new(x, y);
            float distance = Vector2.DistanceSquared(from, candidate);
            if (distance >= best) return;
            best = distance;
            selected = candidate;
        }
    }

    private static unsafe bool IsShell(nint window)
    {
        char* data = stackalloc char[64];
        int length = GetClassNameW(window, data, 64);
        ReadOnlySpan<char> name = new(data, length);
        return length == 0 || name is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    private delegate bool Visit(nint window, nint data);
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(Visit callback, nint data);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")]
    private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")]
    private static extern unsafe int GetClassNameW(nint window, char* buffer, int size);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, uint attribute, out Rect rect, uint size);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, uint attribute, out int value, uint size);
}
