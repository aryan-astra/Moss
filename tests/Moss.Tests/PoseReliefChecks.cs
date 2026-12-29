using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

internal static class PoseReliefChecks
{
    // Measure actual pad spacing in the orthographic view. Separation in
    // depth alone disappears as a pet turns through profile.
    static float Height(Vector3 v) => .9270248f * v.Y - .375f * v.Z;

    public static void Run()
    {
        var rig = new Skeleton();
        var greeting = new Pose(Act.Speak, Heading: PI / 2);
        rig.Solve(Species.Dog, greeting);
        var start = rig.Chest;
        var planted = rig.Feet[0];
        rig.Solve(Species.Dog, greeting with { Progress = .4f });
        if (rig.Chest.X < start.X + 2 || rig.Feet[0] != planted)
            throw new Exception("Greeting lost its forward lean or lifted the support");

        foreach (var pet in new[] { Species.Cat, Species.Dog, Species.Bean })
        foreach (int side in new[] { -1, 1 })
        {
            var high = new Pose(Act.Drag, Progress: 1, Heading: side * 34 * PI / 180,
                AimX: side * 14, AimY: -35, Listening: true);
            rig.Solve(pet, high);
            for (int i = 0; i < 2; i++)
            {
                float height = Height(rig.Feet[i] - rig.Head);
                if (pet == Species.Cat ? height > -22 : height < 23)
                    throw new Exception($"{pet} hid its reaching paw {i} at {high.Heading} radians");
            }

            var level = high with { AimX = side * 33, AimY = 0, Heading = side * 7 * PI / 180 };
            rig.Solve(pet, level);
            for (int i = 0; i < 2; i++)
                if (Height(rig.Feet[i] - rig.Head) > -16)
                    throw new Exception($"{pet} reached over its eyes at chest height");

            var wave = new Pose(Act.Wave, Direction: side, Progress: .4f);
            int hand = side < 0 ? 0 : 1;
            rig.Solve(pet, wave);
            var raised = rig.Feet[hand] - rig.Roots[hand];
            for (int angle = -180; angle <= 180; angle += 15)
            {
                float heading = angle * PI / 180;
                rig.Solve(pet, wave with { Heading = heading });
                var local = Transform(rig.Feet[hand] - rig.Roots[hand], Quaternion.Conjugate(rig.BodyRotation));
                if (Distance(local, raised) > .001f)
                    throw new Exception($"{pet} left its waving paw behind at {angle} degrees");

                foreach (var aim in new[] { high, level, level with { AimY = 22 } })
                {
                    rig.Solve(pet, aim with { Heading = heading });
                    var gap = rig.Feet[1] - rig.Feet[0];
                    if (new Vector2(gap.X, Height(gap)).Length() < 16)
                        throw new Exception($"{pet} merged its paws at {angle} degrees, height {aim.AimY}");
                    if (aim.AimY < 0) continue;
                    var forward = Transform(UnitZ, rig.BodyRotation);
                    var extension = (rig.Feet[0] + rig.Feet[1] - rig.Roots[0] - rig.Roots[1]) * .5f;
                    if (Dot(extension, forward) < 5)
                        throw new Exception($"{pet} reached behind itself at {angle} degrees, height {aim.AimY}");
                }
            }
        }
    }
}
