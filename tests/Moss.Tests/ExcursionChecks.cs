using System.Drawing;
using System.Numerics;
using Moss.Core;
using Moss.Windows;

public static class ExcursionChecks
{
    public static void Run()
    {
        Corners();
        Flight();
        Timing();
        Perches();
    }

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException($"Excursion: {reason}");
    }

    private static void Corners()
    {
        Rectangle area = new(-1920, -260, 1920, 1020);
        Activity[] corners = [Activity.TopLeft, Activity.TopRight, Activity.BottomLeft, Activity.BottomRight];
        foreach (float scale in new[] { .56f, 1f, 2.25f })
        {
            Vector2[] points = corners.Select(c => Excursion.Corner(area, scale, c)).ToArray();
            Check(points[0].X == points[2].X && points[1].X == points[3].X &&
                points[0].X < points[1].X && points[0].Y < points[2].Y, "corner order");
            Check(Excursion.Floor(area, scale, -1) == points[2] &&
                Excursion.Floor(area, scale, 2) == points[3], "taskbar endpoints");
            foreach (var start in points)
            foreach (var end in points)
            {
                var trip = new Excursion();
                trip.Start(start, end, scale, false, area);
                var frame = trip.Step(0);
                Check(frame.Origin == start, "wrong starting point");
                int jumps = 0, lands = 0;
                Act previous = Act.Idle;
                for (int i = 0; i < 8 * 60 && !trip.Arrived; i++)
                {
                    float heading = frame.Pose.Heading;
                    frame = trip.Step(1f / 60);
                    var pose = frame.Pose;
                    Check(Math.Abs(pose.Heading - heading) <= .201f, "snapped while turning");
                    Check(frame.Origin.X >= points[0].X - .01f && frame.Origin.X <= points[1].X + .01f &&
                        frame.Origin.Y >= area.Top + 114 * scale - .01f && frame.Origin.Y <= points[2].Y + .01f,
                        "overshot a screen edge");
                    Check(pose.Lift is >= 0 and <= 1 && pose.Progress is >= 0 and <= 1, "invalid rig timing");
                    if (pose.Action == Act.Jump && previous != Act.Jump) jumps++;
                    if (pose.Action == Act.Land && previous != Act.Land) lands++;
                    previous = pose.Action;
                }
                Check(trip.Arrived && frame.Origin == end && frame.Pose.Action == Act.Idle, "missed corner");
                Check(jumps == lands && (start == end || jumps > 0), "missing jump or landing");
                if (start == points[2] && end == points[3] && scale == 1)
                    Check(jumps > 1, "long floor crossing needs more than one hop");
            }
        }
    }

    private static void Flight()
    {
        Vector2 start = new(300, 760), end = new(820, 420);
        var trip = new Excursion();
        trip.Start(start, end, 1, false, new(0, 0, 1280, 900));
        var gather = trip.Step(.08f);
        Check(gather.Pose.Action == Act.Jump && gather.Pose.Progress < .16f &&
            gather.Origin == start && gather.Pose.Lift == 0, "slid during crouch");
        List<Vector2> flight = [];
        float rebound = 0;
        for (int i = 0; i < 300 && !trip.Arrived; i++)
        {
            var frame = trip.Step(1f / 120);
            if (frame.Pose.Action == Act.Jump && frame.Pose.Lift > 0) flight.Add(frame.Origin);
            if (frame.Pose.Action == Act.Land)
                rebound = Math.Max(rebound, end.Y - frame.Origin.Y);
        }
        Check(flight.Count > 40 && flight.Min(p => p.Y) < end.Y - 50, "no clearance above ledge");
        for (int i = 2; i < flight.Count; i++)
        {
            Vector2 acceleration = flight[i] - 2 * flight[i - 1] + flight[i - 2];
            Check(Math.Abs(acceleration.X) < .001f &&
                Math.Abs(acceleration.Y - 2300f / (120 * 120)) < .001f, "flight is not ballistic");
        }
        Check(rebound is > 1 and < 8 && trip.Arrived && trip.Step(.5f).Origin == end, "impact failed to settle");
    }

    private static void Timing()
    {
        Rectangle work = new(0, 0, 1600, 960);
        Vector2 a = new(90, 948), b = new(1430, 948);
        var first = new Excursion();
        var second = new Excursion();
        first.Start(a, b, 1, false, work);
        second.Start(a * 2, b * 2, 2, false, new(0, 0, 3200, 1920));
        for (int i = 0; i < 30; i++)
        {
            var few = first.Step(.125f);
            FollowerFrame many = default;
            for (int k = 0; k < 16; ++k) many = second.Step(1f / 128);
            Check(Vector2.Distance(few.Origin, many.Origin / 2) < .01f && few.Pose == many.Pose,
                "DPI or frame-rate drift across a leg boundary");
        }

        first.Start(a, a + new Vector2(42, 0), 1, false, work);
        Check(first.Step(.1f).Pose.Action == Act.Walk, "missed short walk");
        first.Start(a, a + new Vector2(175, 0), 1, false, work);
        Check(first.Step(.1f).Pose.Action == Act.Run, "missed short run");
        first.Start(a, new(800, 240), 1, true, work);
        Check(first.Step(float.NaN).Origin == a && first.Step(-1).Origin == a, "invalid delta changed position");
        for (int i = 0; i < 180 && !first.Arrived; ++i)
        {
            var frame = first.Step(1f / 60);
            Check(frame.Pose.ReducedMotion && frame.Pose.Action is Act.Walk or Act.Idle &&
                frame.Pose.Lift == 0 && frame.Origin.Y >= 240, "reduced motion bounced");
        }
        Check(first.Arrived && first.Step(0).Origin == new Vector2(800, 240), "reduced trip never arrived");
    }

    private static void Perches()
    {
        Rectangle area = new(-1280, -150, 1280, 850);
        Vector2 from = new(-960, 550);
        Rectangle ledge = new(-1210, 200, 1110, 460);
        Rectangle above = new(-1220, 80, 1130, 70);
        Vector2? At(params (Rectangle Bounds, bool Perch)[] windows) => Ledges.Select(area, from, 1, windows);
        Check(At((above, false), (ledge, true)) == null, "headspace obscured");
        Check(At((ledge, true), (above, false)) is { Y: 194 }, "back window obscured front edge");
        Check(At((new(-1200, -120, 600, 450), true), (new(-50, 300, 400, 210), true)) == null,
            "accepted a clipped or too-high ledge");
        var free = At((new(-900, 180, 380, 200), false), (new(-1220, 175, 400, 200), false), (ledge, true));
        Check(free is { X: >= -457 and <= -163, Y: 194 }, "overlapping occluders hid a usable span");
    }
}
