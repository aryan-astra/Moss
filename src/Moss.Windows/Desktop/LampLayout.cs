using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

// A diagonal cord can span a whole monitor while covering very few pixels.
// Cut long pulls into disjoint horizontal bands, each cropped to the artwork
// passing through it. A parked or hanging bulb still uses one small layer.
internal static class LampLayout
{
    public const int MaxBands = 12;

    public static int Measure(PullCord cord, bool glow, Vector2 anchor,
        float dpi, Rectangle screen, Span<Rectangle> output)
    {
        const int fixtureLeft = -LampArt.MountWidth / 2 - 2;
        float fixtureRight = PullCord.Dock.X + LampArt.KeeperWidth / 2 + 2;
        const int fixtureBottom = LampArt.MountHeight + 2;
        float radius = glow ? LampArt.Extent : LampArt.ColdExtent;
        Vector2 lo = Vector2.Min(new(fixtureLeft, 0), cord.Center - new Vector2(radius));
        Vector2 hi = Vector2.Max(new(fixtureRight, fixtureBottom), cord.Center + new Vector2(radius));
        foreach (var point in cord.Points)
        {
            lo = Vector2.Min(lo, point - new Vector2(5));
            hi = Vector2.Max(hi, point + new Vector2(5));
        }
        var start = anchor + lo * dpi;
        var end = anchor + hi * dpi;
        var area = Rectangle.Intersect(screen, Rectangle.FromLTRB((int)Floor(start.X),
            (int)Floor(start.Y), (int)Ceiling(end.X), (int)Ceiling(end.Y)));
        if (area.Width <= 0 || area.Height <= 0) return 0;
        if (area.Width < 384 || area.Height < 256 || (long)area.Width * area.Height < 270000)
        {
            output[0] = area;
            return 1;
        }

        int count = 0;
        int step = Math.Max(192, (area.Height + MaxBands - 1) / MaxBands);
        var rope = cord.Points;
        for (int top = area.Top; top < area.Bottom; top += step)
        {
            int bottom = Math.Min(area.Bottom, top + step);
            float y0 = (top - anchor.Y) / dpi, y1 = (bottom - anchor.Y) / dpi;
            float left = float.PositiveInfinity, right = float.NegativeInfinity;
            if (y0 < fixtureBottom)
            {
                left = fixtureLeft;
                right = fixtureRight;
            }
            if (cord.Center.Y + radius >= y0 && cord.Center.Y - radius <= y1)
            {
                left = Min(left, cord.Center.X - radius);
                right = Max(right, cord.Center.X + radius);
            }
            for (int i = 1; i < rope.Length; ++i)
            {
                Vector2 a = rope[i - 1], b = rope[i];
                if (a.Y > b.Y) (a, b) = (b, a);
                if (b.Y < y0 - 5 || a.Y > y1 + 5) continue;
                // Include the width of the beads and round caps. Clip steep
                // segments to the band so a long, taut pull stays narrow.
                float x0 = a.X, x1 = b.X;
                if (b.Y - a.Y > .001f)
                {
                    float slope = (b.X - a.X) / (b.Y - a.Y);
                    x0 += slope * Max(0, y0 - 5 - a.Y);
                    x1 -= slope * Max(0, b.Y - y1 - 5);
                }
                left = Min(left, Min(x0, x1) - 5);
                right = Max(right, Max(x0, x1) + 5);
            }
            if (right <= left) continue;
            int x = Math.Max(area.Left, (int)Floor(anchor.X + left * dpi));
            int stop = Math.Min(area.Right, (int)Ceiling(anchor.X + right * dpi));
            if (stop > x) output[count++] = Rectangle.FromLTRB(x, top, stop, bottom);
        }
        return count;
    }
}
