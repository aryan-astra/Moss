using System.Numerics;
using Moss.Core;

internal static class ChaseChecks
{
    internal static void Run()
    {
        PlantedStride();
        TurnAndBrake();
        PivotInPlace();
        QuietPointer();
        RestTransitions();
        ContinuingWiggles();
        UpwardClick();
        Rolling();
        CloseFollow();
    }

    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException($"Chase: {detail}");
    }

    static void PlantedStride()
    {
        foreach (var companion in Roster.Companions)
        foreach (bool sculpted in new[] { false, true })
        foreach (float dpi in new[] { 1f, 1.75f })
        foreach (int fps in new[] { 30, 60, 144 })
        foreach (var velocity in new[] { new Vector2(95, 0), new Vector2(-132, 176), new Vector2(550, 0) })
        {
            var settings = companion.Select(new Preferences { Sculpted = sculpted });
            var pet = companion.Name;
            float scale = dpi * settings.Size / 100, dt = 1f / fps;
            var follower = new Follower(11);
            var frame = follower.Step(default, settings, 0, dpi);
            float launch = 0, brake = 0;
            for (int i = 1; i <= 3 * fps; i++)
            {
                var previous = frame;
                var pointer = velocity * (Math.Min(i, 2 * fps) * dt * scale);
                frame = follower.Step(new(pointer), settings, dt, dpi);
                var pose = frame.Pose;
                Check(pose.StrideDistance is >= 24 and <= 48 && pose.TravelWeight is >= 0 and <= 1 &&
                    pose.Push is >= -1 and <= 1, $"invalid stride or drive for {pet} at {fps} Hz");
                if (i < fps) launch = MathF.Max(launch, pose.Push);
                if (i > 2 * fps) brake = MathF.Min(brake, pose.Push);
                if (i < fps || i > 2 * fps || pose.Travel != TravelMode.Ground) continue;

                // Project one phase increment back to the screen. A foot
                // in stance should cancel the distance the body advanced.
                var ground = (frame.Origin - previous.Origin) / scale;
                ground.Y /= settings.Sculpted ? Choreography.ModelDepth : .62f;
                float cycles = MathF.IEEERemainder(pose.Phase - previous.Pose.Phase, MathF.Tau) / MathF.Tau;
                float expected = ground.Length();
                float cadence = Personality.For(settings).Travel == TravelMode.Grip ? 3.2f : 5.5f;
                expected = MathF.Min(expected, cadence * dt * pose.StrideDistance * 2.36f);
                float slip = MathF.Abs(expected - cycles * pose.StrideDistance * 2.36f);
                Check(slip < .003f && pose.TravelWeight > .99f, $"{pet} slipped {slip} at {fps} Hz");
            }
            Check(launch > .06f && brake < -.06f && MathF.Abs(frame.Pose.Push) < .01f &&
                frame.Pose.TravelWeight < .01f,
                $"{pet} {fps} Hz {velocity}: drive {launch}, brake {brake}, settle {frame.Pose.TravelWeight}");
        }
    }

    static void TurnAndBrake()
    {
        var options = new Preferences { Size = 100, Pet = Species.BlackCat, Guest = true };
        FollowerFrame? reference = null;
        foreach (int fps in new[] { 20, 30, 60, 120, 144, 240 })
        {
            var f = new Follower(2);
            float dt = 1f / fps;
            var frame = f.Step(default, options, 0);
            for (int i = 1; i <= fps; i++)
                frame = f.Step(new(new Vector2(550, 0) * (i * dt)), options, dt);
            reference ??= frame;
            Check(Vector2.Distance(frame.Origin, reference.Value.Origin) < .25f &&
                MathF.Cos(frame.Pose.Phase - reference.Value.Pose.Phase) > .995f, $"{fps} Hz sprint drift");

            // The cursor is still to the right of the cat when it starts
            // turning. A slight upward slant must not send the face away.
            for (int i = 1; i <= fps; i++)
            {
                var before = frame.Pose;
                frame = f.Step(new(new Vector2(550, 0) - new Vector2(550, 50) * (i * dt)), options, dt);
                float yaw = MathF.IEEERemainder(frame.Pose.Heading - before.Heading, MathF.Tau);
                Check(MathF.Abs(yaw) < 12 * dt && MathF.Abs(frame.Pose.Heading) < 1.8f, "spun through the back");
                if (i == (int)MathF.Ceiling(.15f * fps)) Check(frame.Pose.Heading < .9f, "hesitated on reversal");
                if (i == (int)MathF.Ceiling(.4f * fps)) Check(frame.Pose.Heading < -1.4f, "missed the turn");
            }
        }
    }

    static void PivotInPlace()
    {
        foreach (int fps in new[] { 30, 60, 144 })
        foreach (int side in new[] { -1, 1 })
        foreach (bool reduced in new[] { false, true })
        {
            var settings = new Preferences { Size = 100, Gap = 26, ReducedMotion = reduced };
            var f = new Follower(53);
            f.Resume(new Vector2(0, 40), 1);
            // Reverse through the cat's center without leaving its clearance
            // circle. Any foot travel must come from the change of heading.
            var start = f.Step(new(new Vector2(side * 82, 0)), settings, 0);
            float dt = 1f / fps;
            var pose = start.Pose;
            for (int i = 1; i <= fps / 4; i++)
            {
                var point = new Vector2(side * (82 - 420 * i * dt), 0);
                var frame = f.Step(new(point), settings, dt);
                Check(frame.Origin == start.Origin && frame.Pose is { Speed: 0, Push: 0 },
                    $"pivot moved the body at {fps} Hz");
                float yaw = MathF.Abs(frame.Pose.Heading - pose.Heading);
                float step = MathF.IEEERemainder(frame.Pose.Phase - pose.Phase, MathF.Tau);
                pose = frame.Pose;
                if (reduced)
                    Check(pose.Action == Act.Idle && step == 0 && pose.TravelWeight == 0, "reduced pivot stepped");
                else if (yaw > 2 * dt)
                    Check(pose.Action == Act.Walk && step > yaw && step <= 5.5f * dt * MathF.Tau,
                        $"feet locked or skipped while turning at {fps} Hz");
            }
            if (!reduced) Check(pose.TravelWeight is > .5f and < .8f, "pivot should use shorter steps");
        }
    }

    static void QuietPointer()
    {
        var settings = new Preferences { Size = 36 };
        var f = new Follower(7);
        FollowerFrame frame = default;
        for (int i = 0; i < 200; i++) frame = f.Step(default, settings, .2f);
        for (int i = 0; i < 100; i++)
        {
            var sample = new PointerSample(i % 2 == 0 ? Vector2.One : Vector2.Zero);
            var next = f.Step(sample, settings, .045f);
            Check(next.Pose.Action == Act.Sleep && next.Origin == frame.Origin, "jitter disturbed a sleeping pet");
        }
        var wake = f.Step(new(new Vector2(3, 0)), settings, .045f);
        Check(wake.Pose.Action == Act.Wake && MathF.Abs(wake.Pose.Heading) < .01f,
            "small deliberate motion should wake the pet without spinning it");
    }

    static void RestTransitions()
    {
        foreach (int fps in new[] { 20, 60, 144 })
        foreach (int tempo in new[] { 50, 80, 150 })
        foreach (bool reduced in new[] { false, true })
        {
            var settings = new Preferences { Tempo = tempo, Pet = Species.BlackCat, Guest = true, ReducedMotion = reduced };
            float dt = 1f / fps, tick = dt * tempo / 80;
            var follower = new Follower(83);
            Pose last = follower.Step(default, settings, 0).Pose;
            for (int i = 1; i * tick < 16; i++)
            {
                float t = i * tick;
                var pose = follower.Step(default, settings, dt).Pose;
                if (t < 1.7f) Check(pose.Action == Act.Idle && pose.Seated == 0 && pose.Phase == 0,
                    "stepped or sat while settling");
                if (t is > 2.6f and < 4) Check(pose.Action == Act.Sit && pose.Seated == 1, "did not settle");
                if (reduced && t is > 2.6f and < 14.99f)
                    Check(pose.Action == Act.Sit && pose.Seated == 1, "reduced sitter stood up");
                if (!reduced && t is > 12.01f and < 13.29f)
                    Check(pose.Action == Act.Stretch && MathF.Abs(pose.Progress - (t - 12) / 1.3f) < .002f,
                        $"stretch timing drift at {fps} Hz");
                if (t is > 13.31f and < 13.99f) Check(pose.Action == Act.Sit, "skipped settling back down");
                if (t is > 14.41f and < 14.99f)
                    Check(pose.Drowsiness > last.Drowsiness && pose.Blink == pose.Drowsiness && pose.Seated == 1,
                        "eyes did not gradually close while seated");
                if (t > 15.01f) Check(pose.Action == Act.Sleep && pose.Blink == 1, "sleep timing drift");
                Check(MathF.Abs(pose.Seated - last.Seated) <= 10.01f * MathF.Max(dt, tick) &&
                    pose.Resting == 0, "posture snapped or dropped between clips");
                last = pose;
            }
            Check(last.Seated == 1, "did not sleep seated");
            var nudge = new PointerSample(new Vector2(6, 0));
            for (int i = 0; i * tick < .8f; i++)
            {
                var pose = follower.Step(nudge, settings, dt).Pose;
                if (i * tick < .64f)
                    Check(pose.Action == Act.Wake && pose.Seated <= last.Seated && pose.Resting == 0 &&
                          last.Seated - pose.Seated <= 2.32f * tick, "wake cut short or snapped upright");
                if (i * tick > .66f) Check(pose.Action != Act.Wake && pose.Seated == 0, "lingering wake");
                last = pose;
            }

            for (int i = 0; i * tick < 16; i++) follower.Step(nudge, settings, dt);
            var dash = follower.Step(new(new Vector2(490, 20)), settings, dt).Pose;
            Check(dash.Action != Act.Wake && dash.Seated is > 0 and < 1 && dash.Resting == 0, "slept through a sweep");

            follower.Reset();
            Pose nod = default;
            for (int i = 0; i * tick < 15 && nod.Doze < .4f; i++)
                nod = follower.Step(default, settings, dt).Pose;
            var interrupted = follower.Step(nudge, settings, dt).Pose;
            Check(nod.Blink is > 0 and < 1 && interrupted.Action == Act.Wake &&
                interrupted.Blink == nod.Blink && interrupted.Doze == nod.Doze && interrupted.Seated == 1,
                "interrupted nod snapped awake");
        }
    }

    static void ContinuingWiggles()
    {
        var options = new Preferences();
        foreach (int fps in new[] { 20, 60, 120 })
        foreach (float dpi in new[] { 1f, 2f })
        foreach (var (width, act) in new[] { (25, Act.Purr), (85, Act.Tumble) })
        {
            var f = new Follower(11);
            f.Step(default, options, .23f, dpi);
            int ticks = fps / 10;
            float dt = 1f / fps;
            float progress = -1;
            for (int i = 1; i <= 8 * ticks; ++i)
            {
                int x = ticks - Math.Abs(i % (2 * ticks) - ticks);
                var pose = f.Step(new(new Vector2(width * dpi * x / ticks, 0)), options, dt, dpi).Pose;
                if (i <= 3 * ticks) continue;
                Check(pose.Action == act && pose.Progress > progress, $"{fps} Hz wiggle interrupted {act}");
                progress = pose.Progress;
            }
            Check(f.Step(new(default, Pressed: Buttons.Right), options, dt, dpi).Pose.Action == Act.Right,
                "wiggle blocked a deliberate strike");
        }
    }

    static void UpwardClick()
    {
        var settings = new Preferences();
        var f = new Follower(2);
        float dt = 1f / 60;
        Pose last = default;
        for (int i = 0; i <= 60; i++)
            last = f.Step(new(new Vector2(0, -4 * i)), settings, dt).Pose;
        Check(last.Travel == TravelMode.Ground && MathF.Cos(last.Heading) < -.99f,
            "moving up did not show the back of the walking cat");
        for (int i = 0; i < 15; i++)
        {
            var press = i == 0 ? Buttons.Left : Buttons.None;
            var pose = f.Step(new(new Vector2(0, -240), Pressed: press), settings, dt).Pose;
            Check(pose.Action == Act.Left &&
                MathF.Abs(MathF.IEEERemainder(pose.Heading - last.Heading, MathF.Tau)) < 12.01f * dt,
                "click during upward pursuit snapped the body");
            last = pose;
        }
    }

    static void Rolling()
    {
        var f = new Follower();
        var options = new Preferences();
        f.Step(new(default, Wheel: 120), options, 0);
        var next = f.Step(new(new Vector2(22, 0), Wheel: -120), options, .25f);
        Check(next.Pose is { Action: Act.Roll, Direction: 1 }, "scroll jitter interrupted a roll");
        for (int i = 0; i < 3; i++) next = f.Step(new(new Vector2(22, 0)), options, .25f);
        Check(next.Pose is { Action: Act.Roll, Direction: -1 } &&
            MathF.Abs(next.Pose.Progress - (.8f / Choreography.Duration(Act.Roll) - 1)) < .001f,
            "queued roll lost time at a frame boundary");
        Check(f.Step(new(new Vector2(180, 0)), options, .05f).Pose.Action != Act.Roll,
            "moving away failed to release the roll");
    }

    static void CloseFollow()
    {
        foreach (var (id, reach) in new[] { ("snorlax", 74), ("midnight", 83), ("sphynx", 83),
                     ("collie", 74), ("retriever", 74) })
        foreach (int size in new[] { 36, 56, 160 })
        foreach (float dpi in new[] { 1f, 1.75f })
        {
            var pet = Roster.Companions.Single(c => c.Id == id);
            var options = pet.Select(new Preferences { Size = size, Gap = 8 });
            float scale = size * dpi / 100;
            var f = new Follower(12);
            var pointer = new Vector2(-840, 568);
            f.Resume(pointer + new Vector2(225, 40) * scale, scale);
            FollowerFrame frame = default;
            for (int i = 0; i < 60; i++) frame = f.Step(new(pointer), options, 1f / 60, dpi);
            var center = frame.Origin - Vector2.UnitY * (40 * scale);
            float radius = Vector2.Distance(center, pointer);
            Check(MathF.Abs(radius - reach * scale - 2 * dpi) < .1f, $"{id} lost the silhouette margin");
            var hit = f.Step(new(pointer, Pressed: Buttons.Left), options, .016f, dpi);
            var target = new Vector2(hit.Pose.AimX, hit.Pose.AimY) * (2.36f * scale);
            Check(Vector2.Distance(center + target, pointer) < .01f && f.Grip == 0,
                "near strike aim changed with DPI or size");
        }
    }
}
