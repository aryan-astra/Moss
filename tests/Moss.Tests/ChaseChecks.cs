using System.Numerics;
using Moss.Core;

internal static class ChaseChecks
{
    internal static void Run()
    {
        PlantedStride();
        TurnAndBrake();
        QuietPointer();
    }

    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException($"Chase: {detail}");
    }

    static void PlantedStride()
    {
        foreach (var companion in Roster.Companions)
        foreach (float dpi in new[] { 1f, 1.75f })
        foreach (int fps in new[] { 30, 60, 144 })
        foreach (var velocity in new[] { new Vector2(95, 0), new Vector2(-132, 176), new Vector2(550, 0) })
        {
            var settings = companion.Select(new Preferences { Sculpted = companion.Guest });
            var pet = companion.Name;
            float scale = dpi * settings.Size / 100, dt = 1f / fps;
            var follower = new Follower(11);
            var frame = follower.Step(default, settings, 0, dpi);
            float launch = 0, brake = 0;
            for (int i = 1; i <= 3 * fps; i++)
            {
                var previous = frame;
                var pointer = velocity * (Math.Min(i, 2 * fps) * dt * scale);
                frame = follower.Step(new(pointer), settings, dt, dpi);
                var pose = frame.Pose;
                Check(pose.StrideDistance is >= 24 and <= 48 && pose.TravelWeight is >= 0 and <= 1 &&
                    pose.Push is >= -1 and <= 1, $"invalid stride or drive for {pet} at {fps} Hz");
                if (i < fps) launch = MathF.Max(launch, pose.Push);
                if (i > 2 * fps) brake = MathF.Min(brake, pose.Push);
                if (i < fps || i > 2 * fps || pose.Travel != TravelMode.Ground) continue;

                // Project one phase increment back to the screen. A foot
                // in stance should cancel the distance the body advanced.
                var ground = (frame.Origin - previous.Origin) / scale;
                ground.Y /= .62f;
                float cycles = MathF.IEEERemainder(pose.Phase - previous.Pose.Phase, MathF.Tau) / MathF.Tau;
                float expected = ground.Length();
                if (settings.Pet == Species.Octopus)
                    expected = MathF.Min(expected, 3.2f * dt * pose.StrideDistance * 2.36f);
                float slip = MathF.Abs(expected - cycles * pose.StrideDistance * 2.36f);
                Check(slip < .003f && pose.TravelWeight > .99f, $"{pet} slipped {slip} at {fps} Hz");
            }
            Check(launch > .06f && brake < -.06f && MathF.Abs(frame.Pose.Push) < .01f &&
                frame.Pose.TravelWeight < .01f,
                $"{pet} {fps} Hz {velocity}: drive {launch}, brake {brake}, settle {frame.Pose.TravelWeight}");
        }
    }

    static void TurnAndBrake()
    {
        var options = new Preferences { Size = 100, Pet = Species.BlackCat, Guest = true };
        FollowerFrame? reference = null;
        foreach (int fps in new[] { 20, 30, 60, 120, 144, 240 })
        {
            var f = new Follower(2);
            float dt = 1f / fps;
            var frame = f.Step(default, options, 0);
            for (int i = 1; i <= fps; i++)
                frame = f.Step(new(new Vector2(550, 0) * (i * dt)), options, dt);
            reference ??= frame;
            Check(Vector2.Distance(frame.Origin, reference.Value.Origin) < .25f &&
                MathF.Cos(frame.Pose.Phase - reference.Value.Pose.Phase) > .995f, $"{fps} Hz sprint drift");

            // The cursor is still to the right of the cat when it starts
            // turning. A slight upward slant must not send the face away.
            for (int i = 1; i <= fps; i++)
            {
                var before = frame.Pose;
                frame = f.Step(new(new Vector2(550, 0) - new Vector2(550, 50) * (i * dt)), options, dt);
                float yaw = MathF.IEEERemainder(frame.Pose.Heading - before.Heading, MathF.Tau);
                Check(MathF.Abs(yaw) < 12 * dt && MathF.Abs(frame.Pose.Heading) < 1.8f, "spun through the back");
                if (i == (int)MathF.Ceiling(.15f * fps)) Check(frame.Pose.Heading < .9f, "hesitated on reversal");
                if (i == (int)MathF.Ceiling(.4f * fps)) Check(frame.Pose.Heading < -1.4f, "missed the turn");
            }
        }
    }

    static void QuietPointer()
    {
        var settings = new Preferences { Size = 36 };
        var f = new Follower(7);
        FollowerFrame frame = default;
        for (int i = 0; i < 200; i++) frame = f.Step(default, settings, .2f);
        for (int i = 0; i < 100; i++)
        {
            var sample = new PointerSample(i % 2 == 0 ? Vector2.One : Vector2.Zero);
            var next = f.Step(sample, settings, .045f);
            Check(next.Pose.Action == Act.Sleep && next.Origin == frame.Origin, "jitter disturbed a sleeping pet");
        }
        var wake = f.Step(new(new Vector2(3, 0)), settings, .045f);
        Check(wake.Pose.Action == Act.Wake && MathF.Abs(wake.Pose.Heading) < .01f,
            "small deliberate motion should wake the pet without spinning it");
    }
}
