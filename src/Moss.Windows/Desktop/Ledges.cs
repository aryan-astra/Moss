using System.Numerics;
using System.Runtime.InteropServices;

namespace Moss.Windows;

internal static class Ledges
{
    private const uint ExtendedFrameBounds = 9, Cloaked = 14;
    private const int ExtendedStyle = -20;
    private const int Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;

    private const int EdgeDepth = 16;

    // All coordinates are physical desktop pixels. Never inspect titles,
    // application names or pixels. An opaque tool palette may block a top
    // even though it isn't a surface itself.
    private static bool Enumerate(Rectangle area, Func<Rectangle, bool, bool> visit)
    {
        return EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || IsIconic(window)) return true;
            var style = GetWindowLongPtrW(window, ExtendedStyle);
            if ((style & Transparent) != 0) return true;
            GetWindowThreadProcessId(window, out uint pid);
            if (pid == Environment.ProcessId || IsShell(window)) return true;
            if (DwmGetWindowAttribute(window, Cloaked, out int cloaked, 4) == 0 && cloaked != 0)
                return true;
            if (DwmGetWindowAttribute(window, ExtendedFrameBounds, out Rect frame, 16) != 0 &&
                !GetWindowRect(window, out frame)) return true;
            var box = Rectangle.FromLTRB(frame.Left, frame.Top, frame.Right, frame.Bottom);
            if (!box.IntersectsWith(area) || box.Width <= 0 || box.Height <= 0) return true;
            bool ledge = !IsZoomed(window) && (style & (ToolWindow | NoActivate)) == 0 &&
                box.Height >= 50 && box.Width >= 80;
            return visit(box, ledge);
        }, 0);
    }

    public static IReadOnlyList<Rectangle> Snapshot(Rectangle area) => Snapshot(area, 0);

    public static IReadOnlyList<Rectangle> Snapshot(Rectangle area, float scale)
    {
        List<(Rectangle Bounds, bool Perch)> windows = [];
        bool complete = Enumerate(area, (box, perch) =>
        {
            windows.Add((box, perch));
            return true;
        });
        return complete ? Visible(area, windows, scale) : [];
    }

    // Return exposed horizontal spans, preserving the actual top of each
    // window. Clipping a hidden top to the screen edge would invent a ledge.
    internal static IReadOnlyList<Rectangle> Visible(Rectangle area,
        IReadOnlyList<(Rectangle Bounds, bool Perch)> windows, float scale)
    {
        List<Rectangle> surfaces = [], blockers = [];
        for (int i = 0; i < windows.Count; ++i)
        {
            var (bounds, perch) = windows[i];
            int top = bounds.Top, bottom = Math.Min(bounds.Bottom, area.Bottom);
            float clearance = top - 127 * scale;
            if (!perch || clearance < area.Top || bottom - top < EdgeDepth) continue;
            int left = Math.Max(area.Left, bounds.Left), right = Math.Min(area.Right, bounds.Right);
            blockers.Clear();
            for (int j = 0; j < i; ++j)
            {
                var other = windows[j].Bounds;
                if (other.Top < top + EdgeDepth && other.Bottom > clearance)
                    blockers.Add(other);
            }
            blockers.Sort(static (a, b) => a.Left.CompareTo(b.Left));
            foreach (var blocker in blockers)
            {
                if (blocker.Left >= right) break;
                AddSpan(left, blocker.Left);
                left = Math.Max(left, blocker.Right);
            }
            AddSpan(left, right);

            void AddSpan(int start, int end)
            {
                if (end - start < EdgeDepth) return;
                // A second window lower down can hide the side of a climb.
                int floor = bottom;
                for (int j = 0; j < i; ++j)
                {
                    var front = windows[j].Bounds;
                    if (front.Top >= top + EdgeDepth && front.Right > start && front.Left < end)
                        floor = Math.Min(floor, front.Top);
                }
                surfaces.Add(Rectangle.FromLTRB(start, top, end, floor));
            }
        }
        return surfaces;
    }

    public static Vector2? Find(Rectangle area, Vector2 from, float scale, bool random = false) =>
        Find(area, from, scale, Snapshot(area, scale), random);

    public static Vector2? Find(Rectangle area, Vector2 from, float scale,
        IReadOnlyList<Rectangle> surfaces, bool random = false) =>
        Choose(area, from, scale, surfaces, random ? Random.Shared : null);

    internal static Vector2? Select(Rectangle area, Vector2 from, float scale,
        IReadOnlyList<(Rectangle Bounds, bool Perch)> windows, Random? random = null) =>
        Choose(area, from, scale, Visible(area, windows, scale), random);

    private static Vector2? Choose(Rectangle area, Vector2 from, float scale,
        IReadOnlyList<Rectangle> surfaces, Random? random)
    {
        float half = 63 * scale;
        int count = 0;
        float best = float.PositiveInfinity;
        Vector2? selected = null;
        foreach (var surface in surfaces)
        {
            float y = surface.Top - 6 * scale;
            float left = Math.Max(area.Left, surface.Left) + half;
            float right = Math.Min(area.Right, surface.Right) - half;
            if (right < left || y - 121 * scale < area.Top || surface.Top >= area.Bottom) continue;
            if (random != null)
            {
                // Reservoir sampling gives each usable span an equal chance.
                if (random.Next(++count) == 0) selected = new(left + random.NextSingle() * (right - left), y);
                continue;
            }

            float x = Math.Clamp(from.X, left, right);
            x += ((left + right) * .5f - x) * .22f;
            Vector2 candidate = new(x, y);
            float distance = Vector2.DistanceSquared(from, candidate);
            if (distance >= best) continue;
            best = distance;
            selected = candidate;
        }
        return selected;
    }

    // Recheck just the occupied silhouette. The first overlapping window
    // either still supports both paws, or has covered the old perch.
    public static bool StillValid(Rectangle area, Vector2 ground, float scale)
    {
        bool supported = false;
        Enumerate(area, (box, perch) =>
        {
            if (Support(ground, scale, box, perch) is not bool result) return true;
            supported = result;
            return false;
        });
        return supported;
    }

    internal static bool? Support(Vector2 ground, float scale, Rectangle box, bool perch)
    {
        float left = ground.X - 63 * scale, right = ground.X + 63 * scale;
        float top = ground.Y + 6 * scale;
        if (box.Right <= left || box.Left >= right || box.Top >= top + EdgeDepth ||
            box.Bottom <= ground.Y - 121 * scale) return null;
        return perch && MathF.Abs(box.Top - top) < .5f && box.Left <= left && box.Right >= right;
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
