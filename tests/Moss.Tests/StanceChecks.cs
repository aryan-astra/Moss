using Moss.Core;
using static System.Numerics.Vector3;

public static class StanceChecks
{
    public static void Run()
    {
        var rig = new Skeleton();
        foreach (var pet in new[] { Species.Cat, Species.BlackCat })
        foreach (int side in new[] { -1, 1 })
        for (int turn = 0; turn < 24; turn++)
        {
            float heading = MathF.Tau * turn / 24;
            int hand = side < 0 ? 0 : 1;
            int support = 1 - hand;
            rig.Solve(pet, new(Act.Idle, Heading: heading));
            var planted = rig.Feet[support];
            var left = rig.Feet[2];
            var right = rig.Feet[3];
            foreach (int aim in new[] { -42, 0, 42 })
            {
                var pose = new Pose(hand == 0 ? Act.Left : Act.Right, Progress: .55f,
                    Heading: heading, AimX: aim, AimY: -42);
                rig.Solve(pet, pose);
                if (rig.Feet[support] != planted)
                    throw new Exception($"{pet} moved its supporting paw from {planted} to {rig.Feet[support]} during {pose}");
                float length = Distance(rig.Roots[support], planted);
                if (length > 32)
                    throw new Exception($"{pet} stretched its supporting foreleg to {length} during {pose}");

                // Follow the second paw from first contact into a two-paw hold.
                var previous = planted;
                for (int frame = 0; frame <= 32; frame++)
                {
                    var drag = pose with { Action = Act.Drag, SupportPaw = side * (1 - frame / 32f) };
                    rig.Solve(pet, drag);
                    var joining = rig.Feet[support];
                    if (rig.Feet[2] != left || rig.Feet[3] != right || rig.Hip.Y > 22)
                        throw new Exception($"{pet} rose off its haunches during {drag}");
                    if (joining.Y < previous.Y || Distance(previous, joining) > 6 ||
                        rig.Feet[hand].Y <= rig.Head.Y || frame == 32 && joining.Y <= rig.Head.Y)
                        throw new Exception($"{pet} broke the overhead grip during {drag}");
                    previous = joining;
                }
            }
        }

        var moving = new Pose(Act.Drag, AimY: -42, Speed: 100, Phase: .75f * MathF.Tau);
        rig.Solve(Species.Cat, moving);
        if (rig.Feet[2].Y <= 6 || rig.Feet[3].Y != 6)
            throw new Exception("The cat stopped stepping during a moving grip");
        rig.Solve(Species.Cat, moving with { ReducedMotion = true });
        if (rig.Feet[2].Y != 6 || rig.Feet[3].Y != 6 || rig.Hip.Y > 22)
            throw new Exception("The cat stood up during a reduced-motion grip");
    }
}
