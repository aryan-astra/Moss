using Moss.Windows;
using Moss.Core;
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
        RealSides();
    }

    static void RealSides()
    {
        Rectangle area = new(0, 0, 1400, 900);
        Rectangle window = new(150, 300, 1040, 600);
        var cut = Ledges.Terrain(area, [(new(520, 230, 240, 120), false), (window, true)], 1);
        Check(cut.Count == 2 && cut[0].LeftDepth == 600 && cut[0].RightDepth == 0 &&
            cut[1].LeftDepth == 0 && cut[1].RightDepth == 600, "occluder became a climbable wall");
        var clip = Ledges.Terrain(area, [(new(-90, 300, 1000, 600), true)], 1).Single();
        Check(clip.LeftDepth == 0 && clip.RightDepth == 600, "clipped monitor edge became a wall");
        var covered = Ledges.Terrain(area, [(new(90, 460, 130, 300), false), (window, true)], 1);
        Check(covered.Single().LeftDepth == 160 && covered.Single().RightDepth == 600,
            "a single obstruction shortened both walls");
        var cat = Personality.For(Species.Cat);
        var floor = new Vector2(200, 888);
        var spot = Ledges.Find(area, floor, 1, covered, false, cat);
        Check(spot.HasValue && covered.Single().Supports(spot.Value, 1), "lost usable right-side route");
        var penguin = Personality.For(Species.Penguin);
        Check(Ledges.Find(area, floor, 1, covered, false, penguin) == null, "penguin accepted a wall climb");
        var step = Ledges.Terrain(area, [(new(150, 870, 560, 100), true)], 1);
        Check(Ledges.Find(area, floor, 1, step, false, penguin).HasValue, "penguin lost its short hop");
        var floating = Ledges.Terrain(area, [(new(400, 240, 560, 180), true)], 1);
        Check(Ledges.Find(area, floor, 1, floating, false, cat) == null, "claimed unreachable floating wall");
        Check(Ledges.Find(area, floor, 1, floating, false, Personality.For(Species.Finch)).HasValue,
            "rejected a clear flight path");
    }

    private static void Check(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException($"Ledges: {detail}");
    }
}
