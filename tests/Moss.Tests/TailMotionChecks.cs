using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

public static class TailMotionChecks
{
    public static void Run()
    {
        var rig = new Skeleton();
        foreach (var pet in new[] { Species.Cat, Species.BlackCat })
        {
            var hold = new Pose(Act.Drag, Time: .42f, Progress: 1, AimY: -42);
            foreach (var action in new[] { Act.Walk, Act.Run, Act.Bound, Act.Drag })
            for (int i = 0; i < 48; i++)
            {
                float time = i / 30f;
                var pose = action == Act.Drag ? hold with { Time = time } : Choreography.Preview(action, time, 0);
                rig.Solve(pet, pose);
                var tail = rig.Tail;
                Check(tail[^1].Y > tail[0].Y + 20, $"{pet} dropped the tail in {action}");
                Check(Dot(tail[1] - tail[0], tail[^1] - tail[^2]) < 0, $"{pet} lost the hook in {action}");
            }

            rig.Solve(pet, hold);
            var tip = rig.Tail[^1] - rig.Tail[0];
            rig.Solve(pet, hold with { Action = Act.Both, Progress = .55f });
            Check(Distance(tip, rig.Tail[^1] - rig.Tail[0]) < .01f, $"{pet} tail snapped at release");
            rig.Solve(pet, new(Act.Idle, Time: hold.Time));
            Check(tip.Y > rig.Tail[^1].Y - rig.Tail[0].Y + 3, $"{pet} failed to raise the tail on a catch");

            // Compare in hip space so movement of the body cannot pass for balance.
            foreach (float heading in new[] { 0, PI })
            {
                rig.Solve(pet, hold with { Heading = heading, AimX = -42, AimY = 0 });
                float left = rig.Tail[^1].X - rig.Tail[0].X;
                rig.Solve(pet, hold with { Heading = heading, AimX = 42, AimY = 0 });
                Check(left > rig.Tail[^1].X - rig.Tail[0].X + 8, $"{pet} failed to balance a sideways reach");
            }
        }

        foreach (var pet in new[] { Species.Cat, Species.BlackCat, Species.Dog, Species.Mouse, Species.Fox })
        {
            var sleep = new Pose(Act.Sleep, Progress: 1);
            rig.Solve(pet, sleep);
            var tip = rig.Tail[^1];
            if (pet is Species.Cat or Species.BlackCat)
                Check(tip.Y < 10, $"{pet} raised its tail in sleep");
            rig.Solve(pet, sleep with { Time = 1.3f, Twitch = 1, TailTurn = 1, Seated = 1, Resting = 0 });
            Check(Distance(tip, rig.Tail[^1]) < .01f, $"{pet} twitched through sleep");
            rig.Solve(pet, new(Act.Wake));
            Check(Distance(tip, rig.Tail[^1]) < .01f, $"{pet} tail snapped on waking");
        }
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Tail: {message}");
    }
}
