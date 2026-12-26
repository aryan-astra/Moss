using Moss.Core;
using System.Numerics;

public static class MovementChecks
{
    private static readonly Preferences Options = new() { Size = 100 };
    private const float Tick = 1f / 60;

    public static void Run()
    {
        FollowAndBrake();
        GaitsAndScale();
        RestAndWake();
        PawsAndDrag();
        Gestures();
        Previews();
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException($"Movement: {description}");
    }

    private static void FollowAndBrake()
    {
        Vector2 start = new(-1370, -500);
        for (int k = 0; k < 8; k++)
        {
            var follower = new Follower();
            float a = k * MathF.Tau / 8;
            Vector2 direction = new(MathF.Sin(a), MathF.Cos(a));
            var f = follower.Step(new(start), Options, Tick);
            for (int i = 1; i <= 60; i++)
            {
                var next = follower.Step(new(start + direction * (10 * i)), Options, Tick);
                float turn = MathF.IEEERemainder(next.Pose.Heading - f.Pose.Heading, MathF.Tau);
                Check(MathF.Abs(turn) <= 12.01f * Tick, "instant turn");
                f = next;
            }
            Check(f.Pose.Action == Act.Bound, "fast travel must bound");
            Vector2 end = start + direction * 600;
            for (int i = 0; i < 60; ++i) f = follower.Step(new(end), Options, Tick);
            Check(f.Pose.Action == Act.Idle && f.Pose.Speed < .1f, "did not brake");
            Check(MathF.Cos(f.Pose.Heading - a) > .995f, "incorrect compass heading");
            float clearance = Vector2.Distance(end, f.Origin - new Vector2(0, 40));
            Check(MathF.Abs(clearance - (56 + Options.Gap)) < .2f, "incorrect resting clearance");
            for (int i = 0; i < 90; ++i)
            {
                var next = follower.Step(new(end), Options, Tick);
                float yaw = MathF.IEEERemainder(next.Pose.Heading - f.Pose.Heading, MathF.Tau);
                Check(MathF.Abs(yaw) < .21f, "sudden turn at rest");
                f = next;
            }
            Check(f.Pose.Action == Act.Sit && MathF.Abs(f.Pose.Heading) < .02f, "did not turn toward viewer");
        }
    }

    private static void GaitsAndScale()
    {
        static FollowerFrame Glide(int fps, int speed, Preferences options, float dpi = 1)
        {
            var follower = new Follower();
            var frame = follower.Step(new(Vector2.Zero), options, 0, dpi);
            for (int i = 1; i <= fps; i++)
                frame = follower.Step(new(new Vector2(speed * i * dpi / fps, 0)), options, 1f / fps, dpi);
            return frame;
        }

        var slow = Glide(60, 95, Options);
        var fast = Glide(60, 220, Options);
        Check(slow.Pose.Action == Act.Walk && fast.Pose.Action == Act.Run, "walk and run thresholds");
        var high = Glide(144, 220, Options, 2);
        Check(Vector2.Distance(high.Origin / 2, fast.Origin) < 1, "refresh or DPI drift");
        Check(MathF.Cos(high.Pose.Phase - fast.Pose.Phase) > .99f, "stride phase drift");
        var relaxed = Glide(60, 220, Options with { Speed = 40 });
        var eager = Glide(60, 220, Options with { Speed = 200 });
        Check(eager.Origin.X > relaxed.Origin.X + 25, "speed setting had no effect");
        Check(Glide(60, 550, Options with { ReducedMotion = true }).Pose.Action == Act.Run,
            "reduced motion still bounds");

        var follower = new Follower();
        foreach (int size in new[] { 48, 160 })
        {
            var settings = Options with { Size = size, Gap = 80 };
            var frame = follower.Step(default, settings, Tick, 1.5f);
            for (int i = 0; i < 120; ++i) frame = follower.Step(default, settings, Tick, 1.5f);
            var body = frame.Origin / 1.5f - Vector2.UnitY * (.4f * size);
            Check(MathF.Abs(body.Length() - (.56f * size + 80)) < .1f, "gap scaled with size");
        }
    }

    private static void RestAndWake()
    {
        var follower = new Follower();
        var states = new List<Act>();
        FollowerFrame frame = default;
        for (int i = 0; i < 240; ++i)
        {
            frame = follower.Step(default, Options, .1f);
            if (states.Count == 0 || states[^1] != frame.Pose.Action) states.Add(frame.Pose.Action);
        }
        Check(states.SequenceEqual([Act.Idle, Act.Sit, Act.Stretch, Act.Lie, Act.Sleep]), "rest order");
        Check(frame.Pose.Blink == 1 && frame.Pose.Progress == 1, "sleep must stay asleep");
        Check(follower.Step(new(Vector2.One), Options, Tick).Pose.Action == Act.Sleep, "subtle jitter woke pet");
        Check(follower.Step(new(new Vector2(12, 0)), Options, Tick).Pose.Action == Act.Wake, "missed wake");
        follower.Reset();
        Check(follower.Step(default, Options, Tick) == new Follower().Step(default, Options, Tick), "stale reset");
    }

    private static void PawsAndDrag()
    {
        foreach ((Buttons button, Act paw) in new[] { (Buttons.Left, Act.Left), (Buttons.Right, Act.Right),
                     (Buttons.Middle, Act.Both), (Buttons.Left | Buttons.Right, Act.Both) })
        {
            var follower = new Follower();
            var tap = follower.Step(new(default, Pressed: button), Options, Tick);
            Check(tap.Pose.Action == paw, $"missed quick {button} tap");
            Check(follower.Step(default, Options, .14f).Contact == 1, "tap did not connect");
            follower.Step(default, Options, .24f);
            Check(follower.Step(default, Options, .14f).Contact == 0, "tap did not release");
            follower.Step(new(default, button), Options, Tick);
            var hold = follower.Step(new(default, button), Options, .23f);
            Check(hold.Pose.Action == Act.Drag && hold.Contact == 1, "long hold");
        }

        var dragger = new Follower();
        dragger.Step(new(default, Buttons.Left), Options, Tick);
        var first = dragger.Step(new(new Vector2(8, 0), Buttons.Left), Options, Tick);
        var second = dragger.Step(new(default, Buttons.Left), Options, Tick);
        Check(first.Pose.Action == Act.Drag && first.Contact == 1 && second.Contact == 1, "reversal detached paws");
        Check(MathF.Abs(second.Pose.Phase - first.Pose.Phase) > .2f, "hind legs froze on reversal");
        var chord = dragger.Step(new(default, Buttons.Left | Buttons.Right), Options, Tick);
        Check(chord.Pose.Action == Act.Drag && chord.Contact == 1, "second button detached paws");
        Check(dragger.Step(default, Options, Tick).Contact == 1, "drag release snapped");
        Check(dragger.Step(default, Options, .23f).Contact == 0, "drag failed to release");
    }

    private static void Gestures()
    {
        static Act Shake(int distance, bool reduced = false)
        {
            var follower = new Follower();
            var settings = Options with { ReducedMotion = reduced };
            var frame = follower.Step(default, settings, Tick);
            for (int i = 0; i < 4; ++i)
                frame = follower.Step(new(new Vector2((1 - i % 2) * distance, 0)), settings, .06f);
            return frame.Pose.Action;
        }
        Check(Shake(25) == Act.Purr && Shake(110) == Act.Tumble, "shake strength");
        Check(Shake(110, true) is not (Act.Tumble or Act.Purr), "reduced motion shake");

        var follower = new Follower();
        var roll = follower.Step(new(default, Wheel: -120), Options, Tick);
        Check(roll.Pose.Action == Act.Roll && roll.Pose.Direction == -1, "wheel direction");
        var next = follower.Step(new(default, Wheel: 12), Options, Tick);
        Check(next.Pose.Direction == -1 && next.Pose.Progress > 0, "wheel interrupted a revolution");
        for (int i = 0; i < 40; i++) next = follower.Step(default, Options, Tick);
        Check(next.Pose.Action == Act.Roll && next.Pose.Direction == 1, "queued reversal");
        follower.Reset();
        Check(follower.Step(new(default, Busy: true), Options, Tick).Pose.Action == Act.Busy, "busy cursor");
        Check(follower.Step(new(default, Volume: true), Options, Tick).Pose.Action == Act.Speak, "volume event");
    }

    private static void Previews()
    {
        foreach (Act action in Enum.GetValues<Act>())
        {
            float duration = Choreography.Duration(action);
            var follower = new Follower();
            follower.Play(action);
            Check(follower.Step(default, Options, Tick).Pose.Action == action, $"tray demo {action}");
            for (int i = 0; i < 200; i++)
            {
                Pose p = Choreography.Preview(action, duration * i / 100, .5f);
                Check(p.Action == action && p.Progress is >= 0 and <= 1 && p.Heading == .5f &&
                      p.Blink is >= 0 and <= 1 && p.Twitch is >= 0 and <= 1 &&
                      p.Phase is >= 0 and <= MathF.Tau && p.Direction is -1 or 1, $"bad {action} preview");
            }
        }
    }
}
