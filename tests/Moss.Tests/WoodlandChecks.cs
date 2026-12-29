using Moss.Core;
using Moss.Windows;
using System.Numerics;
using static System.Numerics.Vector3;

internal static class WoodlandChecks
{
    public static void Run()
    {
        CheckSleepTransitions();
        var rig = new Skeleton();
        foreach (int degrees in new[] { -45, 0, 34, 45 })
        {
            float heading = degrees * MathF.PI / 180;
            var pose = Choreography.Preview(Act.Sleep, 1.27f, heading);
            rig.Solve(Species.Bean, pose);
            var palm = rig.Feet[0];
            float low = float.MaxValue, high = float.MinValue;
            for (int frame = 0; frame <= 48; frame++)
            {
                rig.Solve(Species.Bean, pose with { Time = 1.27f + frame / 12f });
                low = Math.Min(low, rig.Head.Y);
                high = Math.Max(high, rig.Head.Y);
                var smile = Canvas3D.Project(rig.Head + Transform(new Vector3(0, -9, 35) * rig.Squash, rig.HeadRotation));
                for (int hand = 0; hand < 2; hand++)
                {
                    var paw = Canvas3D.Project(rig.Feet[hand]);
                    if (Vector2.Distance(new(smile.X, smile.Y), new(paw.X, paw.Y)) < 12)
                        throw new Exception($"Moss covered the sleeping smile at {degrees} degrees");
                }
                if (rig.Lid < .99f || Distance(palm, rig.Feet[0]) > .01f)
                    throw new Exception("Moss woke or slid a paw while breathing");
            }
            if (high - low is < .9f or > 2.5f)
                throw new Exception("Moss lost the gentle rise and fall of sleep");
            rig.Solve(Species.Bean, pose with { ReducedMotion = true });
            var still = rig.Head;
            rig.Solve(Species.Bean, pose with { ReducedMotion = true, Time = 3 });
            if (Distance(still, rig.Head) > .01f)
                throw new Exception("Moss bobbed in reduced motion");
        }

        foreach (int side in new[] { -1, 1 })
        {
            var wave = Choreography.Preview(Act.Wave, .84f, -side * 35 * MathF.PI / 180);
            rig.Solve(Species.Bean, wave with { Direction = side });
            var paw = Canvas3D.Project(rig.Feet[side < 0 ? 0 : 1]);
            var eye = rig.Head + Transform(new Vector3(12 * side, 0, 34) * rig.Squash, rig.HeadRotation);
            if (paw.Y > Canvas3D.Project(rig.Head).Y - 6 || side * (paw.X - Canvas3D.Project(eye).X) < 20)
                throw new Exception("Moss waved across the cheek instead of beside it");
        }
    }

    static void CheckSleepTransitions()
    {
        // Freeze the clock where a seated nod becomes sleep and again
        // before waking. The entire model, including its accessories, should match.
        using var art = new PetRenderer();
        var sleep = new Pose(Act.Sleep, Time: 1.27f, Progress: 1, Heading: .35f);
        var nod = sleep with { Action = Act.Sit, Drowsiness = 1 };
        var wake = sleep with { Action = Act.Wake, Progress = 0 };
        foreach (var pet in Roster.Companions)
        foreach (bool anime in new[] { false, true })
        {
            var options = pet.Select(new Preferences { Sculpted = true, Anime = anime, Effects = false });
            var nodding = PortraitChecks.Copy(art.Render(options, nod, .8f));
            var asleep = PortraitChecks.Copy(art.Render(options, sleep, .8f));
            if (art.LiveFrame || art.Bounds.IsEmpty || !nodding.AsSpan().SequenceEqual(asleep))
                throw new Exception($"Sculpted {pet.Id} jumped as it fell asleep, anime={anime}");
            var waking = PortraitChecks.Copy(art.Render(options, wake, .8f));
            if (!asleep.AsSpan().SequenceEqual(waking))
                throw new Exception($"Sculpted {pet.Id} jumped at the start of wake, anime={anime}");
        }
    }
}
