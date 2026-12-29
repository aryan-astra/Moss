using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;

namespace Moss.Windows;

// Leave file info tips room to animate. Observe only visible rectangles
// belonging to the hovered shell view's thread. Never request a file name,
// read a tooltip's contents or send a message to Explorer.
internal sealed class ExplorerHint
{
    readonly Func<Point, uint> threadAt;
    readonly Func<uint, Point, int, Rectangle> find;
    readonly Visit visit;
    uint thread;
    double next, expires;
    Rectangle near, found, lastTip;
    Vector2 target, offset;

    public bool Shifted => offset != default;

    public ExplorerHint(Func<Point, uint>? threadAt = null, Func<uint, Point, int, Rectangle>? find = null)
    {
        this.threadAt = threadAt ?? ExplorerDrag.FileThread;
        this.find = find ?? Find;
        visit = VisitWindow;
    }

    public void Reset()
    {
        thread = 0;
        next = expires = 0;
        lastTip = default;
        target = offset = default;
    }

    // Keep the visible origin with the pose inherited by a pat or media popup.
    public FollowerFrame Update(FollowerFrame step, Point cursor, Rectangle body, Rectangle work, float dpi, double now,
        double still, float dt, bool reduced)
    {
        // Wait for a hover. Even in Explorer there's no window enumeration
        // while moving, and an ordinary app costs just one check per dwell.
        if (still < .18)
        {
            thread = 0;
            next = 0;
        }
        else if (now >= next && (still < 8 || !lastTip.IsEmpty))
        {
            if (thread == 0) thread = threadAt(cursor);
            next = thread == 0 ? double.PositiveInfinity : now + .10;
            if (thread != 0)
            {
                var box = find(thread, cursor, (int)MathF.Ceiling(72 * dpi));
                if (!box.IsEmpty)
                {
                    // Retain the same side through idle breathing, then keep
                    // the area clear while the native window fades out.
                    if (box != lastTip || target == default)
                    {
                        body.Offset(-(int)MathF.Round(offset.X), -(int)MathF.Round(offset.Y));
                        target = Clearance(body, box, work, (int)MathF.Ceiling(10 * dpi));
                    }
                    lastTip = box;
                    expires = now + .38;
                }
            }
        }
        if (now > expires)
        {
            lastTip = default;
            target = default;
        }
        if (offset != target)
        {
            offset = reduced ? target : Vector2.Lerp(offset, target, 1 - MathF.Exp(-27 * dt));
            if (Vector2.DistanceSquared(offset, target) < .25f) offset = target;
        }
        return step with { Origin = step.Origin + offset };
    }

    // Choose the shortest exit that fits on this display. Do not chase
    // a large preview off a narrow screen.
    internal static Vector2 Clearance(Rectangle body, Rectangle tip, Rectangle work, int gap)
    {
        if (body.IsEmpty || tip.IsEmpty) return default;
        tip.Inflate(gap, gap);
        if (!body.IntersectsWith(tip)) return default;
        Vector2 closest = default;
        int distance = int.MaxValue;
        Consider(0, tip.Top - body.Bottom);
        Consider(tip.Left - body.Right, 0);
        Consider(tip.Right - body.Left, 0);
        Consider(0, tip.Bottom - body.Top);
        return closest;

        void Consider(int x, int y)
        {
            int length = Math.Abs(x) + Math.Abs(y);
            if (length >= distance) return;
            var moved = body;
            moved.Offset(x, y);
            if (!work.Contains(moved)) return;
            closest = new(x, y);
            distance = length;
        }
    }

    internal Rectangle Find(uint owner, Point cursor, int radius)
    {
        found = default;
        near = new(cursor.X - radius, cursor.Y - radius, 2 * radius, 2 * radius);
        EnumThreadWindows(owner, visit, 0);
        return found;
    }

    unsafe bool VisitWindow(nint window, nint unused)
    {
        if (!IsWindowVisible(window)) return true;
        char* name = stackalloc char[32];
        var kind = new ReadOnlySpan<char>(name, GetClassNameW(window, name, 32));
        if (kind is not "tooltips_class32" || !GetWindowRect(window, out var r)) return true;
        var bounds = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        if (bounds.Width <= 0 || bounds.Height <= 0 || !near.IntersectsWith(bounds)) return true;
        found = bounds;
        return false;
    }

    delegate bool Visit(nint window, nint data);
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint id, Visit visit, nint data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] static extern unsafe int GetClassNameW(nint window, char* name, int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint window, out Rect rect);
}
