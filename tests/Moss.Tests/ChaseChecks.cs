using System.Numerics;
using Moss.Core;

internal static class ChaseChecks
{
    internal static void Run()
    {
        PlantedStride();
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
                frame.Pose.TravelWeight < .01f, "missing launch, brake or settle");
        }
    }
}
