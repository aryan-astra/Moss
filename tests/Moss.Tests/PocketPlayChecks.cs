using Moss.Core;
using Moss.Windows;
using System.Numerics;

internal static class PocketPlayChecks
{
    internal static void Run()
    {
        foreach (int hz in new[] { 22, 60, 144, 240 })
        foreach (float dpi in new[] { 1f, 1.25f, 2f })
        foreach (var pet in new[] { Species.Cat, Species.Bird })
        {
            Rectangle Rect(int x, int y, int w, int h) => new((int)(x * dpi), (int)(y * dpi),
                (int)(w * dpi), (int)(h * dpi));
            var work = Rect(-1440, -800, 1200, 800);
            var prefs = new Preferences { Pet = pet, Sculpted = hz >= 144 };
            var panel = Rect(-1020, -500, 330, 238);
            var play = new PocketPlay();
            FollowerFrame frame = new(new Vector2(panel.Left - 63 * dpi, panel.Top + 120 * dpi), new Pose(Act.Sit), 0);
            int visited = 0;
            bool paused = false, airborne = false;
            void Trace(int seconds)
            {
                for (int t = 0; t < seconds * hz; t++)
                {
                    var next = play.Step(panel, work, dpi, prefs, frame, 1f / hz);
                    var point = next.Origin - new Vector2(0, 42 * .56f * dpi);
                    Check(Vector2.Distance(frame.Origin, next.Origin) * hz <= 430 * dpi, "bounded velocity");
                    Check(point.X >= work.Left && point.X <= work.Right && point.Y >= work.Top && point.Y <= work.Bottom,
                        "stays on this monitor");
                    Check(MathF.Abs(MathF.IEEERemainder(next.Pose.Heading - frame.Pose.Heading, MathF.Tau)) < 11f / hz,
                        "smooth turns");
                    if (point.X < panel.Left - 49 * dpi) visited |= 1;
                    else if (point.X > panel.Right + 49 * dpi) visited |= 2;
                    else if (point.Y < panel.Top - 49 * dpi) visited |= 4;
                    else if (point.Y > panel.Bottom + 49 * dpi) visited |= 8;
                    else throw new Exception($"Pocket play overlapped the file list at {point} ({panel})");
                    if (next.Pose.Speed > 0)
                        Check((next.Pose.Travel == TravelMode.Fly) == (pet == Species.Bird), "appropriate gait");
                    Check(MathF.Abs(next.Pose.Lift - frame.Pose.Lift) <= 8.11f / hz, "smooth takeoff and landing");
                    if (next.Pose.Lift > .99f) airborne = true;
                    if (next.Pose.Action == Act.Sit) Check(next.Pose.Lift == 0, "land before sitting");
                    if (t > hz && next.Pose.Action == Act.Sit) paused = true;
                    frame = next;
                }
            }
            Trace(18);
            Check(visited == 15 && paused, "lap and curious pause");
            Check(airborne == (pet == Species.Bird), "wings lift on a lap while paws stay grounded");
            play.Reset();
            Check(!play.Active, "resume pointer control after closing");
            panel = Rect(-1440, -800, 330, 238);
            frame = new(new Vector2(panel.Right + 63 * dpi, panel.Top + 120 * dpi), new Pose(Act.Sit), 0);
            visited = 0;
            Trace(12);
            Check(visited == 10, "turn back before blocked edges");
            panel.Height -= (int)(90 * dpi);
            Trace(5);
            var calm = play.Step(panel, work, dpi, prefs with { ReducedMotion = true }, frame, 1f / hz);
            Check(calm.Origin == frame.Origin && calm.Pose is { ReducedMotion: true, Action: Act.Sit }, "reduced motion");
            var tight = play.Step(panel, panel, dpi, prefs with { Size = 160 }, frame, 1f / hz);
            Check(tight.Origin == frame.Origin && tight.Pose.Action == Act.Sit, "no room for a safe path");
        }
    }

    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Pocket play failed on " + label);
    }
}
