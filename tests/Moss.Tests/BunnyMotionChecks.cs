using System.Numerics;
using Moss.Core;
using Moss.Windows;
using static System.MathF;

internal static class BunnyMotionChecks
{
    public static void Run()
    {
        var rig = new Skeleton();
        Pose At(float cycle) => new(Act.Bound, Phase: Tau * cycle, Speed: 450);
        void Solve(float cycle) => rig.Solve(Species.Rabbit, At(cycle));

        Solve(0);
        Check(rig.Feet[0].Y == 6 && rig.Feet[2].Y > 6, "front feet should catch first");
        Solve(.15f);
        var hip = rig.Hip;
        var heel = rig.Feet[2];
        Solve(.25f);
        Check(rig.Feet[0].Y > 6 && rig.Feet[2].Y == 6 && rig.Feet[3].Y == 6, "push from both heels");
        Check(Abs(heel.Z - rig.Feet[2].Z - 14) < .01f, "heel slid during push");
        Solve(.65f);
        Check(rig.Hip.Y > hip.Y + 18 && rig.Feet.All(f => f.Y > 12), "missing airborne phase");
        Check(rig.Head.Z - rig.Hip.Z > 53 && rig.Feet[2].Z < rig.Hip.Z - 14, "hind pair tucked too early");
        var extended = rig.Head;
        var feet = rig.Feet.ToArray();
        Solve(-.35f);
        Check(Vector3.Distance(extended, rig.Head) < .001f &&
            feet.Zip(rig.Feet).All(pair => Vector3.Distance(pair.First, pair.Second) < .001f), "jump on seek");

        var left = Skeleton.RabbitEars(At(.53f), -1);
        var right = Skeleton.RabbitEars(At(.53f), 1);
        Check(left.Back - right.Back is > .03f and < .2f, "ears should follow each other");
        Check(Skeleton.RabbitEars(At(.72f), 1).Bend > Skeleton.RabbitEars(At(.65f), 1).Bend,
            "the ear tips should follow the roots");
        Check(Skeleton.RabbitEars(At(.15f), 1).Back < 0, "missing rebound");
        Check(Skeleton.RabbitEars(At(.65f) with { ReducedMotion = true }, 1) == default, "reduced motion");
        Check(Skeleton.RabbitEars(At(.65f) with { Speed = 0, TravelWeight = .6f }, 1) == default, "pivot");

        using var art = new PetRenderer();
        var rabbit = new Preferences { Pet = Species.Rabbit, Effects = false };
        foreach (bool sculpted in new[] { false, true })
        foreach (int side in new[] { -1, 1 })
        {
            float EarHeight(Pose pose)
            {
                art.Render(rabbit with { Sculpted = sculpted }, pose with { Heading = side * PI / 2 }, 1);
                Check(art.LiveFrame != sculpted, "wrong renderer");
                return art.Head.Y - art.Bounds.Top;
            }
            float alert = EarHeight(At(.15f));
            Check(EarHeight(At(.65f)) < alert - 9, "ears did not trail in profile");
            Check(EarHeight(new(Act.Jump, Progress: .58f, Lift: 1)) < alert - 9, "ears stayed up in a leap");
            Check(EarHeight(At(.65f) with { Speed = 0, TravelWeight = .6f, StrideDistance = 24 }) > alert - 5,
                "ears folded during a stationary turn");
        }
    }

    static void Check(bool valid, string detail)
    {
        if (!valid) throw new InvalidOperationException($"Rabbit motion: {detail}");
    }
}
