using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

internal static class GroundedCatChecks
{
    public static void Run()
    {
        var rig = new Skeleton();
        foreach (var (pet, breed) in new[] { (Species.Cat, (string?)null), (Species.BlackCat, null), (Species.Cat, "munchkin") })
        for (int turn = 0; turn < 16; turn++)
        {
            float angle = MathF.Tau * turn / 16;
            // The follower supplies screen angles, including on diagonals.
            var drag = new Pose(Act.Drag, Heading: angle, AimX: 40 * Sin(angle), AimY: 40 * Cos(angle),
                StrideDistance: 46, Speed: 420);
            rig.Solve(pet, drag, breed);
            var anchor = rig.GripContact(drag);
            var forward = Transform(UnitZ, rig.BodyRotation);
            var lateral = Transform(UnitX, rig.BodyRotation);
            if (Abs(Dot(anchor, lateral)) > .01f || Dot(anchor - rig.Head, forward) < 16)
                throw new Exception($"{pet} missed a straight-ahead grip at {angle}");
            for (int frame = 0; frame < 32; frame++)
            {
                var pose = drag with { Phase = MathF.Tau * frame / 32, Time = frame / 60f };
                rig.Solve(pet, pose, breed);
                if (Distance(anchor, rig.GripContact(pose)) > .001f || rig.Chest.Y > rig.Hip.Y ||
                    Max(rig.Feet[0].Y, rig.Feet[1].Y) > 18)
                    throw new Exception($"{pet} lifted its chest or moved the contact during {pose}");
                if (Min(rig.Feet[2].Y, rig.Feet[3].Y) != 6)
                    throw new Exception($"{pet} lost both rear supports during {pose}");
                if (frame is 8 or 24)
                {
                    var hock = rig.Feet[frame == 8 ? 3 : 2];
                    if (hock.Y < 12 || Dot(hock - rig.Hip, forward) > -3)
                        throw new Exception($"{pet} did not alternate trailing paws during {pose}");
                }
            }

            // A click from a seat and the no-pointer gallery strike should
            // lower the chest and leave the opposite forepaw in place.
            foreach (var action in new[] { Act.Left, Act.Right, Act.Both })
            foreach (float aim in new[] { -42f, 0, 42f })
            {
                var click = new Pose(action, Heading: angle, Seated: 1, AimY: aim);
                rig.Solve(pet, click, breed);
                int support = action == Act.Left ? 1 : 0;
                var planted = rig.Feet[support];
                for (int step = 1; step <= 40; step++)
                {
                    var pose = click with { Progress = step / 40f };
                    rig.Solve(pet, pose, breed);
                    if (action != Act.Both && rig.Feet[support] != planted ||
                        Max(rig.Feet[0].Y, rig.Feet[1].Y) > 18 ||
                        step is >= 10 and <= 22 && rig.Chest.Y > rig.Hip.Y)
                        throw new Exception($"{pet} rose during a seated strike at {pose}");
                }
            }
        }
    }
}
