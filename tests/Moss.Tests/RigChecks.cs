using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

public static class RigChecks
{
    public static void Run()
    {
        var rig = new Skeleton();
        CheckPoses(rig);
        CheckGait(rig);
        CheckContact(rig);
        CheckExpressions(rig);
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Skeleton: {message}");
    }

    static void CheckPoses(Skeleton rig)
    {
        foreach (var pet in Enum.GetValues<Species>())
            foreach (var action in Enum.GetValues<Act>())
                for (int i = 0; i < 24; i++)
                {
                    var pose = Choreography.Preview(action, Choreography.Duration(action) * i / 24, i * PI / 4);
                    rig.Solve(pet, pose);
                    Check(Abs(rig.HeadRotation.LengthSquared() - 1) < .001f, "head rotation");
                    Check(Abs(rig.BodyRotation.LengthSquared() - 1) < .001f, "body rotation");
                    Check(rig.Lid is >= 0 and <= 1 && rig.Mouth is >= 0 and <= 1 && float.IsFinite(rig.Ear), "expression");
                    Check(Inside(rig.Head) && Inside(rig.Chest) && Inside(rig.Hip), "torso outside view");
                    for (int j = 0; j < 4; j++)
                    {
                        Check(Inside(rig.Feet[j]) && Inside(rig.Knees[j]) && Inside(rig.Roots[j]), "limb outside view");
                        Check(rig.Feet[j].Y >= 5.99f && rig.Knees[j].Y >= 5.99f, "limb below floor");
                    }
                    for (int j = 1; j < rig.Tail.Length; j++)
                    {
                        Check(Inside(rig.Tail[j]) && rig.Tail[j].Y >= 5.99f, "tail outside view");
                        Check(Distance(rig.Tail[j], rig.Tail[j - 1]) <= 5.01f, "tail stretched");
                    }
                }

        static bool Inside(Vector3 joint) => Abs(joint.X) < 99 && .927f * joint.Y - .375f * joint.Z is > -59 and < 134;
    }

    static void CheckGait(Skeleton rig)
    {
        // A quarter of a walking stride advances the body 15 units over its planted foot.
        var walk = new Pose(Act.Walk, Speed: 120);
        rig.Solve(Species.Cat, walk);
        Vector3 start = rig.Feet[0];
        rig.Solve(Species.Cat, walk with { Phase = Tau / 4 });
        Check(Distance(start - 15 * UnitZ, rig.Feet[0]) < .01f, "sliding planted paw");
        Check(rig.Feet[1].Y > 10, "opposite paw must swing");
        rig.Solve(Species.Cat, walk with { Heading = PI / 2 });
        Check(Abs(rig.Feet[0].X - start.Z) < .01f && Abs(rig.Feet[0].Z + start.X) < .01f, "quarter turn");
        rig.Solve(Species.Cat, walk with { Phase = Tau });
        Check(Distance(start, rig.Feet[0]) < .01f, "stride loop");
        rig.Solve(Species.Penguin, walk);
        Check(rig.Feet[0].Y > 16 && rig.Feet[1].Y > 16, "wings should clear the floor");
    }

    static void CheckContact(Skeleton rig)
    {
        rig.Solve(Species.Cat, new(Act.Left, Progress: .35f));
        Vector3 left = rig.Feet[0];
        Check(left.X < 0 && left.Z > 50 && rig.Feet[1].Y == 6, "left strike");
        rig.Solve(Species.Cat, new(Act.Right, Progress: .35f));
        Check(rig.Feet[1] == left * new Vector3(-1, 1, 1) && rig.Feet[0].Y == 6, "right strike");
        rig.Solve(Species.Cat, new(Act.Both, Progress: .55f));
        Vector3 a = rig.Feet[0], b = rig.Feet[1];
        Check(a.Z > 50 && b.Z > 50 && Distance(a, b) <= 15, "both paws together");
        rig.Solve(Species.Cat, new(Act.Drag, Time: 3, Phase: .75f * Tau, Speed: 100));
        Check(rig.Feet[0] == a && rig.Feet[1] == b && rig.Feet[2].Y > rig.Feet[3].Y,
            "drag anchors front paws while rear paws walk");
    }

    static void CheckExpressions(Skeleton rig)
    {
        rig.Solve(Species.Cat, new(Act.Sleep, Progress: 1));
        Check(rig.Lid == 1 && rig.Head.Y < 34 && rig.Tail[^1].Y < 10, "curled sleep");
        rig.Solve(Species.Cat, new(Act.Stretch, Progress: .5f));
        Check(rig.Hip.Y > rig.Head.Y && rig.Feet[0].Z > rig.Head.Z, "deep stretch");
        rig.Solve(Species.Cat, new(Act.Speak, Progress: .38f));
        Check(rig.Mouth > .9f, "open mouth");
        rig.Solve(Species.Cat, new(Act.Roll, Progress: .5f));
        Check(Transform(UnitY, rig.BodyRotation).Y < -.99f, "belly up");
        rig.Solve(Species.Cat, new(Act.Roll, Progress: .5f, ReducedMotion: true));
        Check(rig.BodyRotation == Quaternion.Identity && rig.Lid == 0 && rig.Mouth == 0,
            "reduced motion and reset between samples");
    }
}
