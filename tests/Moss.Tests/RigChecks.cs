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
        CheckSprout(rig);
        CheckTentacles(rig);
        CheckHopAndFlight(rig);
        CheckGestures(rig);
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
                    var size = rig.Squash;
                    Check(size.Y > .65f && Abs(size.X * size.Y * size.Z - 1) < .001f, "soft body volume");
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
                    if (pet == Species.Octopus)
                        for (int j = 0; j < 8; j++)
                        {
                            Check(Inside(rig.Arms[j]) && Inside(rig.Elbows[j]) && Inside(rig.Wrists[j])
                                && Inside(rig.Tips[j]) && rig.Tips[j].Y >= 5.99f, "tentacle outside view");
                            if (j < 4) Check(rig.Tips[j] == rig.Feet[j], "arm and cursor targets diverged");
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
        foreach (var species in Enum.GetValues<Species>())
        {
            rig.Solve(species, new(Act.Left, Progress: .35f));
            Check(rig.Feet[0] == left, "left click contact");
            rig.Solve(species, new(Act.Drag, Time: 3, Phase: .75f * Tau, Speed: 100));
            Check(rig.Feet[0] == a && rig.Feet[1] == b, "drag anchors both front paws");
            if (species == Species.Cat) Check(rig.Feet[2].Y > rig.Feet[3].Y, "rear paws walk during drag");
        }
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

    static void CheckSprout(Skeleton rig)
    {
        var bound = new Pose(Act.Bound, Phase: .085f * Tau, Speed: 420);
        rig.Solve(Species.Bean, bound);
        float low = rig.Head.Y;
        Check(rig.Squash.Y < .8f && rig.Squash.X > 1, "sprout compresses before takeoff");
        rig.Solve(Species.Bean, bound with { Phase = .27f * Tau });
        Check(rig.Squash.Y > 1.15f && rig.Squash.X < 1, "sprout stretches on release");
        rig.Solve(Species.Bean, bound with { Phase = .6f * Tau });
        Check(rig.Head.Y > low + 28 && rig.Feet[0].Y > 35, "sprout and hands leave ground together");
        rig.Solve(Species.Bean, bound with { ReducedMotion = true });
        Check(rig.Squash.Y > .94f, "reduced sprout motion");
    }

    static void CheckTentacles(Skeleton rig)
    {
        int moved = 0;
        int[] liftoffs = new int[8];
        for (int frame = 0; frame < 32; frame++)
        {
            rig.Solve(Species.Octopus, new(Act.Walk, Phase: frame * Tau / 64, Speed: 120));
            int raised = 0;
            for (int i = 0; i < 8; i++)
            {
                if (rig.Tips[i].Y <= 7) continue;
                moved |= 1 << i;
                liftoffs[i] |= 1 << frame;
                raised++;
            }
            Check(raised is >= 2 and <= 4, "Inky needs planted arms supporting each step");
        }
        Check(moved == 255 && liftoffs.Distinct().Count() == 8, "all eight arms should take turns");
        rig.Solve(Species.Octopus, new(Act.Idle));
        Check(rig.Tips[0].Y > rig.Wrists[0].Y + 5, "curled arm tip");
        rig.Solve(Species.Cat, default);
        Check(rig.Arms[0] == Zero, "stale tentacles after species change");
    }

    static void CheckHopAndFlight(Skeleton rig)
    {
        var hop = new Pose(Act.Walk, Phase: .16f * Tau, Speed: 120);
        rig.Solve(Species.Rabbit, hop);
        float start = rig.Feet[2].Z, crouch = rig.Hip.Y;
        rig.Solve(Species.Rabbit, hop with { Phase = .24f * Tau });
        Check(Abs(start - rig.Feet[2].Z - 4.8f) < .01f && rig.Feet[2].Y == 6 && rig.Feet[3].Y == 6,
            "rabbit pushes from planted hind pair");
        rig.Solve(Species.Rabbit, hop with { Phase = .68f * Tau });
        Check(rig.Hip.Y > crouch + 12 && rig.Feet.All(v => v.Y > 9), "rabbit flight");
        foreach (var bird in new[] { Species.Finch, Species.Bird, Species.Duck, Species.Aviator })
        {
            float period = bird is Species.Finch or Species.Bird ? PI : Tau;
            var flight = new Pose(Act.Bound, Phase: .32f * period, Speed: 450);
            rig.Solve(bird, flight);
            float high = rig.Feet[0].Y;
            rig.Solve(bird, flight with { Phase = .82f * period });
            Check(high > rig.Feet[0].Y + 35 && rig.Feet[2].Y > 15, "wing stroke and tucked feet");
        }
        rig.Solve(Species.Penguin, hop);
        Check(rig.Head.X < 0 && rig.Feet[2].Y == 6, "penguin shifts weight over supporting foot");
    }

    static void CheckGestures(Skeleton rig)
    {
        rig.Solve(Species.Cat, new(Act.Jump, Progress: .58f, Lift: 1));
        Check(rig.Feet.All(v => v.Y > 15), "airborne paw tuck");
        rig.Solve(Species.Cat, new(Act.Land, Progress: .23f));
        Check(rig.Chest.Y < 27 && rig.Feet.All(v => v.Y == 6), "landing compression");
        rig.Solve(Species.Cat, new(Act.Pounce, Progress: .68f));
        Check(rig.Feet[0].Z > 50 && rig.Feet[1].Y < 6.01f, "pounce contact");
        rig.Solve(Species.Cat, new(Act.Kick, Progress: .38f, Direction: -1));
        Check(rig.Feet[0].Z > 50 && rig.Feet[1].Y == 6, "kick contact");
        foreach (float hit in new[] { .35f, .8f })
        {
            rig.Solve(Species.Cat, new(Act.Build, Progress: hit));
            Check(rig.Feet[1].Z > 44 && rig.Feet[1].Y < 10, "hammer contact");
        }
    }
}
