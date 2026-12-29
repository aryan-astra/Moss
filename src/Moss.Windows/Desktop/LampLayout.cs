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
        float dpi, Rectangle screen, Span<Rectangle> output, BallChain chain)
    {
        const int fixtureLeft = -LampArt.MountWidth / 2 - 2;
        float fixtureRight = PullCord.Dock.X + LampArt.KeeperWidth / 2 + 2;
        const int fixtureBottom = LampArt.MountHeight + 2;
        float radius = glow ? LampArt.Extent : LampArt.ColdExtent;
        Vector2 lo = Vector2.Min(new(fixtureLeft, 0), cord.Center - new Vector2(radius));
        Vector2 hi = Vector2.Max(new(fixtureRight, fixtureBottom), cord.Center + new Vector2(radius));
        chain.Update(cord);
        var pins = chain.Pins;
        foreach (var point in pins)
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
            // Every part of a connector lies within half a bead pitch
            // of a pin end. Five pixels also covers the bead and antialiasing.
            foreach (var point in pins)
            {
                if (point.Y < y0 - 5 || point.Y > y1 + 5) continue;
                left = Min(left, point.X - 5);
                right = Max(right, point.X + 5);
            }
            if (right <= left) continue;
            int x = Math.Max(area.Left, (int)Floor(anchor.X + left * dpi));
            int stop = Math.Min(area.Right, (int)Ceiling(anchor.X + right * dpi));
            if (stop > x) output[count++] = Rectangle.FromLTRB(x, top, stop, bottom);
        }
        return count;
    }
}
