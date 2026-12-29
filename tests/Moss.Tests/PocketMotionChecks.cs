using Moss.Windows;

internal static class PocketMotionChecks
{
    static readonly PocketPose Rest = new(1, 0, 0, 0, 0);

    public static void Run()
    {
        var motion = new PocketMotion();
        Check(!motion.Active && motion.Step(0, false) == Rest, "Idle changed the pet");
        motion.Hover(true);
        Check(motion.Active && motion.Step(0, false) == Rest, "Drag entry jumped");
        for (int i = 0; i < 10; i++)
        {
            motion.Hover(true);
            motion.Step(.016f, false);
        }
        var peak = motion.Step(.02f, false);
        Check(peak.Scale is > 1.23f and < 1.25f && peak.Welcome == 1, "DragOver reset the bounce");
        var held = motion.Step(3, false);
        Check(held == new PocketPose(1.22f, 0, 1, 0, 0) && motion.Active, "Welcome did not settle");

        motion.Catch();
        motion.Hover(false);
        Check(motion.Step(0, false) == held with { Catch = 1 }, "Drop or trailing leave snapped the pose");
        var air = motion.Step(.16f, false);
        Check(air is { Lift: > 9 and <= 10, Scale: > 1, Welcome: 0, Catch: > .7f }, "Missing catch hop");
        var land = motion.Step(.17f, false);
        Check(land is { Lift: 0, Scale: > .9f and < .97f }, "Missing landing squash");
        Check(motion.Step(.5f, false) == Rest && !motion.Active, "Catch stayed active");

        motion.Send();
        var nod = motion.Step(.09f, false);
        Check(nod is { Lift: >= -3 and < 0, Scale: > .95f and < 1, Send: > .7f, Catch: 0 }, "Missing send nod");
        Check(motion.Step(1, false) == Rest && !motion.Active, "Send stayed active");

        foreach (bool reduced in new[] { false, true })
        {
            var expected = Interrupted(1, reduced);
            foreach (int steps in new[] { 3, 5, 12, 20 }) // 36, 60, 144, 240 Hz
            {
                var actual = Interrupted(steps, reduced);
                for (int i = 0; i < actual.Length; i++)
                    Check(Close(actual[i], expected[i]), $"Frame rate changed pose {i} at {steps * 12} Hz");
            }
        }
    }

    static PocketPose[] Interrupted(int steps, bool reduced)
    {
        var motion = new PocketMotion();
        var poses = new List<PocketPose>();
        void Sample()
        {
            var pose = motion.Step(0, reduced);
            if (poses.Count > 0)
                Check(pose.Scale == poses[^1].Scale && pose.Lift == poses[^1].Lift, "Interruption jumped");
            for (int i = 0; i < steps; i++)
            {
                pose = motion.Step(1f / (12 * steps), reduced);
                Check(pose is { Welcome: >= 0 and <= 1, Catch: >= 0 and <= 1, Send: >= 0 and <= 1 },
                    "Badge amount out of range");
                if (reduced) Check(pose is { Scale: 1, Lift: 0 }, "Reduced motion moved the pet");
            }
            poses.Add(pose);
        }
        motion.Hover(true);
        Sample();
        motion.Hover(false);
        Sample();
        motion.Hover(true);
        Sample();
        motion.Catch();
        Sample();
        motion.Send();
        Sample();
        Check(poses[0].Welcome > 0 && poses[3].Catch > 0 && poses[4].Send > 0, "Lost badge feedback");
        Check(motion.Step(2, reduced) == Rest && !motion.Active, "Interrupted pose did not settle");
        return poses.ToArray();
    }

    static bool Close(PocketPose a, PocketPose b) =>
        Math.Abs(a.Scale - b.Scale) < .0001f && Math.Abs(a.Lift - b.Lift) < .0001f &&
        Math.Abs(a.Welcome - b.Welcome) < .0001f && Math.Abs(a.Catch - b.Catch) < .0001f &&
        Math.Abs(a.Send - b.Send) < .0001f;

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Pocket motion: {message}");
    }
}
