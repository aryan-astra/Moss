using System.Numerics;
using Moss.Core;

internal static class PursuitChecks
{
    internal static void Run()
    {
        foreach (var species in Enum.GetValues<Species>())
        foreach (bool toy in new[] { false, true })
        foreach (bool sculpted in new[] { false, true })
        {
            var settings = new Preferences { Pet = species, Sculpted = sculpted };
            var reference = Replay(settings, toy, 60);
            foreach (int hz in new[] { 144, 240 })
            {
                var poses = Replay(settings, toy, hz);
                for (int i = 0; i < poses.Length; i++)
                    Check(Arc(poses[i].Heading, reference[i].Heading) < .15f,
                        $"{species} at {hz} Hz turned differently after {(i + 1) * .25f}s, toy={toy}");
            }
        }
        HighPickup();
        FlickAndRelease();
    }

    static float Arc(float a, float b) => MathF.Abs(MathF.IEEERemainder(a - b, MathF.Tau));

    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException($"Pursuit: {detail}");
    }

    static Pose[] Replay(Preferences settings, bool toy, int hz)
    {
        var follower = new Follower(17);
        float dt = 1f / hz;
        var last = follower.Step(new(default, Buttons.Left, Toy: toy), settings, dt).Pose;
        var poses = new Pose[16];
        // Forward and reverse across each axis. The hand passes through
        // the free pursuit position, but the grip must stay out in front.
        for (int i = 1; i <= 4 * hz; i++)
        {
            float t = (float)i / hz;
            var point = t <= 2 ? new Vector2(600 * (1 - MathF.Abs(t - 1)), -45 * Math.Max(0, t - 1))
                : new Vector2(0, -45 - 600 * (1 - MathF.Abs(t - 3)));
            var pose = follower.Step(new(point, Buttons.Left, Toy: toy), settings, dt).Pose;
            if (t >= .25f)
            {
                Check(pose is { Action: Act.Drag, SupportPaw: 0, Travel: TravelMode.Ground } &&
                    follower.Grip == 1 && Vector2.Distance(point, follower.GripPoint) < .01f,
                    $"{settings.Pet} lost grip at {hz} Hz after {t}s, toy={toy}");
                float aim = MathF.Atan2(pose.AimX, pose.AimY);
                Check(Arc(aim, pose.Heading) < .01f && Arc(aim, last.Heading) < 18 * dt,
                    $"{settings.Pet} snapped its reach while turning at {hz} Hz");
                if (i % (hz / 4) == 0) poses[i / (hz / 4) - 1] = pose;
            }
            last = pose;
        }
        Check(MathF.Sin(poses[3].Heading) > .99f && MathF.Sin(poses[7].Heading) < -.99f &&
            MathF.Cos(poses[11].Heading) < -.99f && MathF.Cos(poses[15].Heading) > .99f,
            $"{settings.Pet} missed a direction at {hz} Hz, toy={toy}");
        return poses;
    }

    static void HighPickup()
    {
        var follower = new Follower(53);
        var settings = new Preferences { Gap = 26 };
        const float dt = 1f / 60;
        follower.Resume(new(0, 80), .56f);
        for (int i = 0; i < 120; i++) follower.Step(default, settings, dt);
        for (int i = 0; i < 25; i++) follower.Step(new(default, Buttons.Left), settings, dt);
        // The pet faces the viewer with its paws already reaching away.
        // Don't drag them down through the face during the half turn.
        for (int i = 1; i <= 20; i++)
        {
            var pose = follower.Step(new(new(i, -3 * i), Buttons.Left), settings, dt).Pose;
            Check(pose.AimY < -30, "upward pickup swung back through the body");
        }
    }

    static void FlickAndRelease()
    {
        var follower = new Follower(29);
        var settings = new Preferences();
        const float dt = 1f / 240;
        var hold = new PointerSample(default, Buttons.Left, Toy: true);
        var pose = follower.Step(hold, settings, dt).Pose;
        Check(pose is { Action: Act.Drag, SupportPaw: 0 }, "a deliberate toy hold became a swat");
        for (int i = 1; i <= 180; i++)
            pose = follower.Step(hold with { Position = new(i, 0) }, settings, dt).Pose;
        hold = hold with { Position = new(152, 0) };
        for (int i = 0; i < 100; i++)
        {
            var previous = pose;
            pose = follower.Step(hold, settings, dt).Pose;
            if (i > 18 && Arc(pose.Heading, previous.Heading) > 3 * dt)
                Check(pose.Speed > 0 && pose.Phase != previous.Phase, "rear paws froze mid-turn");
        }
        Check(MathF.Sin(pose.Heading) < -.99f && follower.GripPoint == hold.Position, "lost a short flick");
        var release = new PointerSample(new(196, -120), Toy: true);
        var open = follower.Step(release, settings, dt).Pose;
        Check(open.Action == Act.Both && open.AimX == pose.AimX && open.AimY == pose.AimY &&
            follower.GripPoint == hold.Position, "throw pulled the opening paws after the toy");
        for (int i = 0; i < 50; i++) follower.Step(release, settings, dt);
        Check(follower.Grip == 0, "toy remained pinned after release");
    }
}
