using Moss.Windows;
using System.Numerics;

public static class LedgeChecks
{
    public static void Run()
    {
        Rectangle area = new(-1440, -220, 1440, 920);
        Rectangle window = new(-1380, 140, 1260, 520);
        Rectangle palette = new(-1000, 60, 400, 160);
        Rectangle lower = new(-690, 290, 440, 340);
        var layers = new[] { (palette, false), (lower, false), (window, true) };
        var exposed = Ledges.Visible(area, layers, 1);
        Check(exposed.SequenceEqual([new Rectangle(-1380, 140, 380, 520), new(-600, 140, 480, 150)]),
            "occluded top or side");
        Check(Ledges.Visible(area, [(area, false), (window, true)], 1).Count == 0, "covered by foreground");
        Check(Ledges.Visible(area, [(new(-1400, -300, 1200, 550), true)], 0).Count == 0, "invented top");
        Check(Ledges.Visible(area, [(window, true), (palette, false)], 1).Single() == window, "z order");
        Check(Ledges.Visible(area, [(new(-1500, 150, 500, 900), true)], 1).Single() ==
              new Rectangle(-1440, 150, 440, 550), "work area clipping");

        Vector2 from = new(-1300, 240);
        Check(Ledges.Find(area, from, 1, exposed) == Ledges.Select(area, from, 1, layers), "snapshot selection");
        Random first = new(517), second = new(517);
        bool left = false, right = false;
        for (int i = 0; i < 32; ++i)
        {
            var chosen = Ledges.Select(area, from, 1, layers, first);
            Check(chosen == Ledges.Select(area, from, 1, layers, second), "seed drift");
            var point = chosen ?? throw new Exception("No exposed surface");
            Check(point.Y == 134 && Ledges.Support(point, 1, window, true) == true, "wrong foot height");
            Check(Ledges.Support(point, 1, palette, false) == null, "covered by palette");
            left |= point.X is >= -1317 and <= -1063;
            right |= point.X is >= -537 and <= -183;
        }
        Check(left && right, "random selection ignored an exposed surface");
        var occupied = new Vector2(-1290, 134);
        Check(Ledges.Support(occupied, 1, new(-1380, 150, 1260, 520), true) == false, "moved window");
        Check(Ledges.Support(occupied, 1, new(-1310, 20, 20, 60), false) == false, "obscured headroom");
        Check(Ledges.Support(occupied, 1, window, false) == false, "ineligible window");
        Check(Ledges.Select(area, from, 4, layers) == null, "high DPI headroom");
    }

    private static void Check(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException($"Ledges: {detail}");
    }
}
