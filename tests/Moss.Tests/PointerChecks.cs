using System.Numerics;
using Moss.Core;
using Moss.Windows;

internal static class PointerChecks
{
    const float Tick = 1f / 60;
    static readonly Preferences Settings = new() { Size = 100 };

    internal static void Run()
    {
        Edges();
        Strikes();
        Grip();
        FastDrag();
        Stride();
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException($"Pointer: {message}");
    }

    static void Edges()
    {
        foreach (var (button, mask) in new[] { (Buttons.Left, 1), (Buttons.Right, 4), (Buttons.Middle, 16) })
        {
            var buffer = new DesktopInput.PressBuffer();
            void Down() => buffer.Add((ushort)mask);
            void Up() => buffer.Add((ushort)(2 * mask));
            Down(); Up(); Down(); Up();
            Check(buffer.Take(0) == button && buffer.Take(0) == button && buffer.Take(0) == 0,
                $"{button} double tap between ticks");
            buffer.Take(button); // polling observed the press before its raw packet
            Down();
            Check(buffer.Take(button) == 0, $"{button} poll/raw duplicate");
            Up(); Down();
            Check(buffer.Take(button) == button, $"{button} re-press without an idle poll");
        }
    }

    static void Strikes()
    {
        foreach (int tempo in new[] { 50, 80, 150 })
        {
            var prefs = Settings with { Tempo = tempo };
            var f = new Follower(26);
            var point = new Vector2(-500, 440);
            var rest = f.Step(new(point), prefs, Tick);
            for (int i = 0; i < 150; i++) rest = f.Step(new(point), prefs, Tick);
            var hits = new List<Act>();
            bool down = false;
            for (int i = 0; i < 65; i++)
            {
                var press = i switch { 0 => Buttons.Left, 2 => Buttons.Right, 4 => Buttons.Middle, _ => Buttons.None };
                var frame = f.Step(new(point, Pressed: press), prefs, Tick);
                if (frame.Contact == 1 && !down) hits.Add(frame.Pose.Action);
                down = frame.Contact == 1;
                Check(f.Grip == 0 && Vector2.Distance(rest.Origin, frame.Origin) < 5.01f,
                    "tap pulled the body onto the pointer");
                Check(MathF.Abs(frame.Pose.Heading - rest.Pose.Heading) < .01f,
                    "stationary strike turned the whole body");
                if (i == 0)
                {
                    var aim = new Vector2(frame.Pose.AimX, frame.Pose.AimY);
                    Check(Vector2.Distance(aim * 2.36f, point - rest.Origin + Vector2.UnitY * 40) < .01f,
                        "incorrect aim in drawing coordinates");
                }
            }
            Check(hits.SequenceEqual([Act.Left, Act.Right, Act.Both]), $"lost rapid strikes at {tempo}%");
        }
    }

    static void Grip()
    {
        var f = new Follower(51);
        var point = new Vector2(700, 200);
        var hold = new PointerSample(point, Buttons.Left);
        f.Step(hold, Settings, Tick);
        for (int i = 0; i < 30; i++)
            Check(f.Step(hold, Settings, Tick).Contact > 0 && f.Grip == 0, "stationary hold slid the pet");
        float weight = 0;
        for (int i = 1; i <= 33; i++)
        {
            point.X += 4;
            var frame = f.Step(hold with { Position = point }, Settings, Tick);
            Check(frame.Pose.Action == Act.Drag && f.Grip >= weight && f.Grip - weight < .17f, "jerky grab");
            weight = f.Grip;
        }
        Check(weight == 1 && Vector2.Distance(point, f.GripPoint) < .01f, "failed to grip moving pointer");
        var grip = f.GripPoint;
        point.X += 2400;
        f.Step(hold with { Position = point }, Settings, Tick);
        Check(Vector2.Distance(grip, f.GripPoint) < 45, "drag teleported across a display");
        Check(f.Step(hold with { Position = point }, Settings, Tick).Pose.Speed > 0,
            "hind feet stopped while catching up to a drag");
        f.Step(new(point), Settings, Tick);
        Check(f.Grip is > 0 and < 1, "abrupt release");
        for (int i = 0; i < 12; i++) f.Step(new(point), Settings, Tick);
        Check(f.Grip == 0, "grip remained after release");
    }

    static void FastDrag()
    {
        var follower = new Follower(73);
        var point = new Vector2(510, 414);
        var area = new Rectangle(0, 0, 1280, 720);
        var paw = new PointF(134, 118);
        var body = new RectangleF(53, 51, 110, 112);
        var settings = new Preferences();
        Point At(Buttons held)
        {
            var frame = follower.Step(new(point, held), settings, Tick);
            return CompanionView.Place(frame with { Contact = follower.Grip },
                follower.GripPoint, area, .56f, paw, body);
        }
        var before = At(Buttons.Left);
        point.X += 6;
        var first = At(Buttons.Left);
        var released = At(Buttons.None);
        Check(Math.Abs(first.X - before.X) <= 6 && Math.Abs(first.Y - before.Y) <= 6,
            "a quick drag skipped its wind-up");
        Check(Math.Abs(first.X - released.X) <= 6 && Math.Abs(first.Y - released.Y) <= 6,
            "a one-frame drag jumped on release");
    }

    static void Stride()
    {
        foreach (var species in Enum.GetValues<Species>())
        {
            var f = new Follower(29);
            var prefs = Settings with { Pet = species };
            var point = new Vector2(780, 900);
            var last = f.Step(new(point), prefs, Tick);
            for (int i = 0; i < 145; i++)
            {
                if (i < 50) point.Y -= 5;
                else if (i < 95) point.X += 2;
                var next = f.Step(new(point), prefs, Tick);
                float delta = MathF.IEEERemainder(next.Pose.Phase - last.Pose.Phase, MathF.Tau);
                Check(MathF.Abs(delta) <= 7.2f * Tick * MathF.Tau, $"{species} phase jumped on landing");
                last = next;
            }
        }
    }
}
