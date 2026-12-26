using System.Drawing;
using System.Numerics;
using Moss.Core;
using Moss.Windows;

public static class ExcursionChecks
{
    public static void Run()
    {
        Corners();
        WindowRoutes();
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
            foreach (var pet in Enum.GetValues<Species>())
            foreach (var start in points)
            foreach (var end in points)
            {
                var trip = new Excursion();
                trip.Start(start, end, scale, false, area, pet);
                var frame = trip.Step(0);
                Check(Vector2.Distance(frame.Origin, start) < .001f, "wrong starting point");
                var traits = Personality.For(pet);
                Vector2 launch = start;
                bool characteristic = false, landed = false, flapped = false;
                for (int i = 0; i < 45 * 60 && !trip.Arrived; i++)
                {
                    var previous = frame;
                    frame = trip.Step(1f / 60);
                    var pose = frame.Pose;
                    Check(Math.Abs(pose.Heading - previous.Pose.Heading) <= .201f, "snapped while turning");
                    Check(frame.Origin.X >= area.Left && frame.Origin.X <= area.Right &&
                        frame.Origin.Y >= area.Top + 114 * scale - .01f && frame.Origin.Y <= points[2].Y + .01f,
                        "overshot a screen edge");
                    Check(pose.Lift is >= 0 and <= 1 && pose.Progress is >= 0 and <= 1 &&
                        float.IsFinite(pose.Phase) && pose.Speed is >= 0 and < 900, "invalid rig timing");
                    if (pose.Action == Act.Jump)
                    {
                        if (previous.Pose.Action != Act.Jump) launch = frame.Origin;
                        Check(Math.Abs(launch.Y - frame.Origin.Y) <= (traits.Leap + .01f) * scale &&
                            Math.Abs(launch.X - frame.Origin.X) <= 205 * scale, "unbounded jump");
                    }
                    characteristic |= pose.Travel == traits.Travel && pose.Lift > .5f && pose.Speed > 0;
                    flapped |= pose.Travel == TravelMode.Fly && pose.Phase > MathF.PI;
                    landed |= pose.Action == Act.Land;
                }
                Check(trip.Arrived && frame.Origin == end && frame.Pose.Action == Act.Idle, "missed corner");
                if (start.Y != end.Y)
                    Check(characteristic && landed, $"missing characteristic travel or landing for {pet}");
                if (traits.Travel == TravelMode.Fly && start != end)
                    Check(flapped, "flight had no wingbeat");
            }
        }
    }

    private static void WindowRoutes()
    {
        Rectangle area = new(0, 0, 1400, 900);
        Rectangle[] steps = [new(332, 634, 450, 266), new(710, 250, 500, 420)];
        Vector2 floor = new(200, 888), top = new(870, 244);
        foreach (var pet in new[] { Species.Cat, Species.Octopus, Species.Dog, Species.Bean })
        foreach (bool ascending in new[] { true, false })
        {
            var trip = new Excursion();
            var (a, b) = ascending ? (floor, top) : (top, floor);
            trip.Start(a, b, 1, false, area, pet, steps);
            bool lower = false, upper = false, rested = false, reversed = false;
            var previous = trip.Step(0);
            for (int i = 0; i < 60 * 20 && !trip.Arrived; ++i)
            {
                var frame = trip.Step(1f / 60);
                var pose = frame.Pose;
                var point = frame.Origin;
                rested |= point.X is > 332 and < 782 && Math.Abs(point.Y - 628) < .1f;
                if (pose.Travel != TravelMode.Ground)
                {
                    float contact = pet == Species.Octopus ? 33 : 42;
                    lower |= Math.Abs(point.X + contact - steps[0].Left) < 1 && point.Y is > 650 and < 880;
                    upper |= Math.Abs(point.X + contact - steps[1].Left) < 1 && point.Y is > 280 and < 610;
                    if (pose.Travel != TravelMode.Hop && previous.Pose.Travel == pose.Travel && pose.Lift > .99f)
                    {
                        float delta = MathF.IEEERemainder(pose.Phase - previous.Pose.Phase, MathF.Tau);
                        Check(pose.Direction == 1 && Math.Abs(point.X - previous.Origin.X) < .01f, "sliding wall grip");
                        if (pet == Species.Octopus)
                        {
                            float cycles = delta / MathF.Tau;
                            Check(Math.Abs(cycles * 60) <= 2.401f &&
                                Math.Abs(53 * cycles - (previous.Origin.Y - point.Y)) < .001f,
                                "octopus reached beyond the planted suction cups");
                        }
                        reversed |= ascending ? delta > 0 : delta < 0;
                    }
                }
                previous = frame;
            }
            Check(trip.Arrived && previous.Origin == b && lower && upper && rested,
                $"ignored exposed window contacts for {pet} ascending={ascending}");
            Check(pet == Species.Bean || reversed, "paw cycle did not follow vertical travel");
        }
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
