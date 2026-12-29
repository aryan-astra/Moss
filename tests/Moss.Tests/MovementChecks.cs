using Moss.Core;
using System.Drawing;
using System.Numerics;

public static class MovementChecks
{
    private static readonly Preferences Options = new() { Size = 100, Gap = 26 };
    private const float Tick = 1f / 60;

    public static void Run()
    {
        FollowAndBrake();
        FollowUpward();
        GaitsAndScale();
        GroundedTurns();
        ChaseChecks.Run();
        PersonalitiesAndWarps();
        GuestMovement();
        LaunchAndLanding();
        RestAndWake();
        PawsAndDrag();
        SupportingPaw();
        PointerChecks.Run();
        PatsAndWiggles();
        ContinuedPetting();
        Gestures();
        TempoAndInterruption();
        ToyAndResume();
        Previews();
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException($"Movement: {description}");
    }

    private static void FollowAndBrake()
    {
        Vector2 start = new(-1370, -500);
        for (int k = 0; k < 8; k++)
        {
            var follower = new Follower();
            float a = k * MathF.Tau / 8;
            Vector2 direction = new(MathF.Sin(a), MathF.Cos(a));
            var f = follower.Step(new(start), Options, Tick);
            for (int i = 1; i <= 60; i++)
            {
                var next = follower.Step(new(start + direction * (10 * i)), Options, Tick);
                float turn = MathF.IEEERemainder(next.Pose.Heading - f.Pose.Heading, MathF.Tau);
                Check(MathF.Abs(turn) <= 12.01f * Tick, "instant turn");
                f = next;
            }
            Check(f.Pose.Action == Act.Bound, "fast travel must bound");
            Vector2 end = start + direction * 600;
            // Check the compass after landing, before the turn to the viewer.
            for (int i = 0; i < 34; ++i) f = follower.Step(new(end), Options, Tick);
            Check(MathF.Cos(f.Pose.Heading - a) > .995f, "incorrect compass heading");
            for (int i = 34; i < 60; ++i) f = follower.Step(new(end), Options, Tick);
            Check(f.Pose.Action == Act.Idle && f.Pose.Speed < .1f, "did not brake");
            float clearance = Vector2.Distance(end, f.Origin - new Vector2(0, 40));
            Check(MathF.Abs(clearance - (56 + Options.Gap)) < .2f, "incorrect resting clearance");
            for (int i = 0; i < 90; ++i)
            {
                var next = follower.Step(new(end), Options, Tick);
                float yaw = MathF.IEEERemainder(next.Pose.Heading - f.Pose.Heading, MathF.Tau);
                Check(MathF.Abs(yaw) < .21f, "sudden turn at rest");
                f = next;
            }
            Check(f.Pose.Action == Act.Sit && MathF.Abs(f.Pose.Heading) < .02f, "did not turn toward viewer");
        }
    }

    private static void FollowUpward()
    {
        foreach (var companion in Roster.Companions)
        foreach (int fps in new[] { 30, 60, 144 })
        foreach (bool sculpted in new[] { false, true })
        {
            var follower = new Follower(53);
            var prefs = companion.Select(Options with { Sculpted = sculpted });
            bool flies = companion.Pet is Species.Bird or Species.Finch or Species.Aviator or Species.Duck;
            float dt = 1f / fps;
            FollowerFrame frame = default;
            for (int i = 0; i <= 2 * fps; ++i)
            {
                var position = new Vector2(300, 500 + 300 * MathF.Abs(i * dt - 1));
                var previous = frame.Pose;
                frame = follower.Step(new(position), prefs, dt);
                var pose = frame.Pose;
                if (i > 0)
                    Check(MathF.Abs(MathF.IEEERemainder(pose.Heading - previous.Heading, MathF.Tau)) < 16 * dt,
                        $"{companion.Id} snapped on a vertical reversal at {fps} Hz");
                Check(pose.Travel == TravelMode.Ground || flies && pose.Travel == TravelMode.Fly,
                    $"{companion.Id} found a wall in open space");
                if (i == fps)
                {
                    Check(MathF.Cos(pose.Heading) < -.985f, $"{companion.Id} failed to face away on ascent");
                    Check(flies ? pose.Lift > .99f : pose.Lift == 0, $"{companion.Id} wrong ascent pose");
                }
            }
            Check(MathF.Cos(frame.Pose.Heading) > .985f, $"{companion.Id} failed to face viewer on descent");
            for (int i = 0; i < fps; ++i)
                frame = follower.Step(new(new Vector2(300, 800)), prefs, dt);
            Check(frame.Pose is { Travel: TravelMode.Ground, Lift: 0 }, $"failed to land {companion.Id}");

            if (!flies) continue;
            follower.Reset();
            for (int i = 0; i <= fps; ++i)
                frame = follower.Step(new(new Vector2(540 * i * dt, 0)), prefs, dt);
            Check(frame.Pose is { Travel: TravelMode.Fly, Lift: 1 }, $"missing fast flight for {companion.Id}");
            follower.Reset();
            for (int i = 0; i <= fps; ++i)
                frame = follower.Step(new(new Vector2(0, -105 * i * dt)), prefs, dt);
            Check(frame.Pose is { Travel: TravelMode.Fly, Lift: 1 }, $"missed gentle takeoff for {companion.Id}");
        }
    }

    private static void GaitsAndScale()
    {
        static FollowerFrame Glide(int fps, int speed, Preferences options, float dpi = 1)
        {
            var follower = new Follower();
            var frame = follower.Step(new(Vector2.Zero), options, 0, dpi);
            for (int i = 1; i <= fps; i++)
                frame = follower.Step(new(new Vector2(speed * i * dpi / fps, 0)), options, 1f / fps, dpi);
            return frame;
        }

        var slow = Glide(60, 95, Options);
        var fast = Glide(60, 220, Options);
        Check(slow.Pose.Action == Act.Walk && fast.Pose.Action == Act.Run, "walk and run thresholds");
        var high = Glide(144, 220, Options, 2);
        Check(Vector2.Distance(high.Origin / 2, fast.Origin) < 1, "refresh or DPI drift");
        Check(MathF.Cos(high.Pose.Phase - fast.Pose.Phase) > .99f, "stride phase drift");
        var retimed = Glide(60, 220, Options with { Tempo = 50 });
        Check(retimed.Origin == fast.Origin && retimed.Pose.Phase == fast.Pose.Phase,
            "animation tempo changed travel or planted feet");
        var relaxed = Glide(60, 220, Options with { Speed = 40 });
        var eager = Glide(60, 220, Options with { Speed = 200 });
        Check(eager.Origin.X > relaxed.Origin.X + 25, "speed setting had no effect");
        Check(Glide(60, 550, Options with { ReducedMotion = true }).Pose.Action == Act.Run,
            "reduced motion still bounds");

        var follower = new Follower();
        foreach (int size in new[] { 36, 160 })
        {
            var settings = Options with { Size = size, Gap = 80 };
            var frame = follower.Step(default, settings, Tick, 1.5f);
            for (int i = 0; i < 120; ++i) frame = follower.Step(default, settings, Tick, 1.5f);
            var body = frame.Origin / 1.5f - Vector2.UnitY * (.4f * size);
            Check(MathF.Abs(body.Length() - (.56f * size + 80)) < .1f, "gap scaled with size");
        }
    }

    private static void GroundedTurns()
    {
        var rig = new Skeleton();
        foreach (var pet in new[] { Species.Rabbit, Species.Penguin, Species.Duck, Species.Aviator, Species.Bird, Species.Finch })
        for (int side = 0; side < 2; side++)
        {
            var pose = new Pose(Act.Walk, Phase: (.25f + side * .5f) * MathF.Tau, Turn: .8f,
                StrideDistance: 24, TravelWeight: .6f);
            rig.Solve(pet, pose);
            float lift = rig.Feet[3 - side].Y - 6;
            Check(rig.Flight == 0 && rig.Feet[2 + side].Y == 6 && lift > 2, $"{pet} missed a grounded turn step");
            if (pet == Species.Rabbit)
                Check(rig.Feet[1 - side].Y == 6 && rig.Feet[side].Y > 8, "rabbit hopped during a pivot");

            rig.Solve(pet, pose with { Action = Act.Idle, TravelWeight = .3f });
            Check(MathF.Abs(rig.Feet[3 - side].Y - 6 - lift * .5f) < .001f, $"{pet} pivot failed to blend");
            rig.Solve(pet, pose with { ReducedMotion = true });
            Check(rig.Feet[2].Y == 6 && rig.Feet[3].Y == 6, $"{pet} stepped during a reduced-motion turn");
        }
    }

    private static void PersonalitiesAndWarps()
    {
        var speeds = new HashSet<int>();
        var gaits = new HashSet<Act>();
        var turns = new HashSet<int>();
        foreach (var pet in Enum.GetValues<Species>())
        {
            var options = Options with { Pet = pet };
            var follower = new Follower(82);
            var frame = follower.Step(default, options, 0);
            float radius = (frame.Origin - Vector2.UnitY * 40).Length();
            var warp = new PointerSample(new(3840, 0));
            float peak = 0, first = 0;
            for (int i = 1; i <= 180; ++i)
            {
                frame = follower.Step(warp, options, Tick);
                if (i == 1) first = frame.Pose.Speed;
                if (i == 5) turns.Add((int)(10000 * frame.Pose.Heading));
                if (i == 12) speeds.Add((int)frame.Pose.Speed);
                float range = Vector2.Distance(frame.Origin - Vector2.UnitY * 40, warp.Position);
                Check(range > radius - .1f, $"{pet} crossed the pointer during braking");
                peak = MathF.Max(peak, frame.Pose.Speed);
            }
            Check(first > 0 && peak > first * 5 && frame.Pose.Speed < .1f, $"{pet} warp acceleration");
            Check(Vector2.Distance(frame.Origin, warp.Position) < 120, $"{pet} did not catch up");
            for (int i = 1; i <= 60; ++i)
                frame = follower.Step(new(warp.Position + Vector2.UnitX * (3 * i)), options, Tick);
            gaits.Add(frame.Pose.Action);
        }
        Check(speeds.Count == Enum.GetValues<Species>().Length, "duplicate sprint profile");
        Check(turns.Count > 10 && gaits.Contains(Act.Run) && gaits.Contains(Act.Walk), "identical steering or gaits");
    }

    private static void GuestMovement()
    {
        var count = new HashSet<Personality>();
        foreach (var companion in Roster.Companions)
        {
            var options = companion.Select(Options);
            var profile = Personality.For(options);
            Check(count.Add(profile), $"duplicate movement profile for {companion.Id}");
            Check(profile.LiveStride(0) == 24 && profile.LiveStride(550) == 48, "stride range");
            if (!companion.Guest) continue;
            var guest = new Follower(34);
            var resident = new Follower(34);
            var plain = Options with { Pet = companion.Pet };
            FollowerFrame a = default, b = default;
            for (int i = 0; i <= 90; i++)
            {
                var sample = new PointerSample(new(4 * i, 0));
                a = guest.Step(sample, options, Tick);
                b = resident.Step(sample, plain, Tick);
            }
            Check(MathF.Abs(a.Pose.StrideDistance - b.Pose.StrideDistance) > .01f,
                $"{companion.Id} inherited its resident's cadence");
            if (companion.Id is "hermit" or "axolotl")
                Check(profile.Travel == TravelMode.Scramble, "shore visitor borrowed suction cups");
        }
        Check(Personality.For(Options with { Guest = true, Breed = "unknown" }) == Personality.For(Species.Cat),
            "unknown breed lost the resident's movement");
    }

    private static void LaunchAndLanding()
    {
        foreach (int fps in new[] { 30, 60, 144 })
        {
            float dt = 1f / fps;
            var f = new Follower(9);
            var target = new PointerSample(new(170, 0));
            f.Step(default, Options, dt);
            f.Step(target, Options, dt);
            var takeoff = f.Step(target, Options, dt);
            Check(takeoff.Pose is { Action: Act.Pounce, Lift: 0 }, "flick skipped gathering");
            float peak = 0;
            for (int i = 0; i < fps; i++)
            {
                var frame = f.Step(target, Options, dt);
                var pose = frame.Pose;
                Check(pose.Lift is >= 0 and <= 1 && frame.Contact == 0, "flick acquired a toy");
                if (pose.Progress < .12f || pose.Progress > .54f)
                    Check(pose.Lift == 0, "flick did not gather and land");
                peak = MathF.Max(peak, pose.Lift);
            }
            Check(peak > .96f, "cat never left the ground during pursuit");

            var bird = Options with { Pet = Species.Bird };
            f.Reset();
            for (int i = 0; i <= fps; i++)
                f.Step(new(new Vector2(420 * i * dt, 0)), bird, dt);
            float prior = 1;
            for (int i = 0; i < fps; ++i)
            {
                var pose = f.Step(new(new Vector2(420, 0)), bird, dt).Pose;
                Check(prior - pose.Lift <= 9.01f * dt, "flight snapped to the ground");
                prior = pose.Lift;
            }
            Check(prior == 0, "wings failed to settle");
        }
    }

    private static void RestAndWake()
    {
        foreach (var companion in Roster.Companions)
        {
            var habits = new HashSet<Act>();
            var sitTimes = new HashSet<int>();
            var settings = companion.Select(Options);
            string pet = companion.Name;
            for (int seed = 0; seed < 8; ++seed)
            {
                var a = new Follower(seed);
                var b = new Follower(seed);
                var states = new List<Act>();
                for (int i = 0; i < 360; ++i)
                {
                    var sample = a.Step(default, settings, .1f);
                    Check(sample == b.Step(default, settings, .1f), "idle seed drift");
                    var act = sample.Pose.Action;
                    Check(act != Act.Lie && sample.Pose.Resting == 0, $"{pet} lay down automatically");
                    if (act is Act.Yawn or Act.Sleep)
                        Check(sample.Pose.Seated == 1, $"{pet} left its seat during {act}");
                    if (states.Count > 0 && states[^1] == act) continue;
                    if (act == Act.Sit && states.Count == 1) sitTimes.Add(i);
                    habits.Add(act);
                    states.Add(act);
                }
                Check(states.Where(act => act is Act.Idle or Act.Sit or Act.Stretch or Act.Sleep)
                    .SequenceEqual([Act.Idle, Act.Sit, Act.Stretch, Act.Sit, Act.Sleep]), $"{pet} rest order");
            }
            Check(sitTimes.Count > 1 && habits.Contains(Personality.For(settings).Habit), $"{pet} lost its habit");
        }

        var follower = new Follower(39);
        FollowerFrame frame = default;
        for (int i = 0; i < 360; ++i) frame = follower.Step(default, Options, .1f);
        Check(frame.Pose.Blink == 1 && frame.Pose.Progress == 1, "sleep must stay asleep");
        Check(follower.Step(new(Vector2.One), Options, Tick).Pose.Action == Act.Sleep, "subtle jitter woke pet");
        Check(follower.Step(new(new Vector2(12, 0)), Options, Tick).Pose.Action == Act.Wake, "missed wake");
        follower.Reset();
        Check(follower.Step(default, Options, Tick) == new Follower().Step(default, Options, Tick), "stale reset");
    }

    private static void PawsAndDrag()
    {
        foreach ((Buttons button, Act paw) in new[] { (Buttons.Left, Act.Left), (Buttons.Right, Act.Right),
                     (Buttons.Middle, Act.Both), (Buttons.Left | Buttons.Right, Act.Both) })
        {
            var follower = new Follower();
            var tap = follower.Step(new(default, Pressed: button), Options, Tick);
            Check(tap.Pose.Action == paw, $"missed quick {button} tap");
            Check(follower.Step(default, Options, .14f).Contact == 1, "tap did not connect");
            follower.Step(default, Options, .24f);
            Check(follower.Step(default, Options, .14f).Contact == 0, "tap did not release");
            follower.Step(new(default, button), Options, Tick);
            var hold = follower.Step(new(default, button), Options, .23f);
            Check(hold.Pose.Action == Act.Drag && hold.Contact == 1, "long hold");
        }

        var dragger = new Follower();
        dragger.Step(new(default, Buttons.Left), Options, Tick);
        var first = dragger.Step(new(new Vector2(8, 0), Buttons.Left), Options, Tick);
        var second = dragger.Step(new(default, Buttons.Left), Options, Tick);
        Check(first.Pose.Action == Act.Drag && first.Contact == 1 && second.Contact == 1, "reversal detached paws");
        Check(MathF.Abs(second.Pose.Phase - first.Pose.Phase) > .2f, "hind legs froze on reversal");
        var chord = dragger.Step(new(default, Buttons.Left | Buttons.Right), Options, Tick);
        Check(chord.Pose.Action == Act.Drag && chord.Contact == 1, "second button detached paws");
        Check(dragger.Step(default, Options, Tick).Contact == 1, "drag release snapped");
        Check(dragger.Step(default, Options, .23f).Contact == 0, "drag failed to release");
        var fast = Options with { Tempo = 150 };
        var held = new PointerSample(default, Buttons.Left);
        dragger.Step(held, fast, Tick);
        Check(dragger.Step(held, fast, .2f).Contact == 1, "fast tempo lifted a held paw");
    }

    private static void SupportingPaw()
    {
        foreach (var (button, side) in new[] { (Buttons.Left, -1), (Buttons.Right, 1) })
        foreach (int fps in new[] { 30, 60, 144 })
        {
            var f = new Follower(9);
            float dt = 1f / fps;
            var hold = new PointerSample(default, button);
            f.Step(hold, Options, dt);
            hold = hold with { Position = new(6, 0) };
            var start = f.Step(hold, Options, dt);
            Check(start.Pose.Action == Act.Drag && start.Pose.SupportPaw == side, "lost first paw");
            var partial = f.Step(hold, Options, dt);
            Check(side * partial.Pose.SupportPaw is > 0 and < 1, "second paw did not begin a step");
            var released = f.Step(new(hold.Position), Options, dt);
            Check(released.Pose.SupportPaw == partial.Pose.SupportPaw && released.Pose.Action == Act.Both,
                "release teleported the supporting paw");
            f.Reset();
            f.Step(hold, Options, dt);
            var single = f.Step(hold, Options, .1f);
            var chord = f.Step(hold with { Held = Buttons.Left | Buttons.Right }, Options, dt);
            Check(chord.Pose.Action == Act.Both && chord.Pose.Progress >= single.Pose.Progress &&
                chord.Pose.SupportPaw == side, "second button restarted the first stroke");
            f.Reset();
            var previous = 1f;
            for (int i = 0; i < fps; i++)
            {
                var frame = f.Step(hold, Options, dt);
                if (frame.Pose.Action != Act.Drag) continue;
                float support = side * frame.Pose.SupportPaw;
                Check(support >= 0 && support <= previous && previous - support < 12 * dt,
                    "hold skipped second-paw join");
                previous = support;
            }
            Check(previous == 0 && f.Grip == 0, "stationary hold failed to settle");
        }
    }

    private static void PatsAndWiggles()
    {
        Vector2 center = new(-1240, 240);
        var still = new FollowerFrame(center + new Vector2(0, 54), new Pose(Act.Sit, Progress: 1), 0);
        foreach (var species in Enum.GetValues<Species>())
        foreach (float dpi in new[] { 1f, 1.75f })
        foreach (int size in new[] { 36, 56, 160 })
        {
            var prefs = Options with { Pet = species, Size = size };
            float r = size * .24f * dpi;
            var head = new RectangleF(center.X - r, center.Y - r, 2 * r, 2 * r);
            var touch = new Affection();
            var frame = still;
            bool Move(float x, float dt = Tick)
            {
                var cursor = new PointerSample(center + Vector2.UnitX * x * r);
                return touch.TryStep(cursor, head, frame, prefs, dpi, dt, out frame);
            }

            Check(!Move(4) && Move(1.24f) && !touch.Touching, $"{species} did not wait on approach");
            Check(Move(.55f) && Move(.3f, .075f) && Move(0, .075f), "lost a slow hand");
            Check(frame.Pose.Action == Act.Pat && touch.Rubbing && frame.Origin == still.Origin, "slow rub");
            for (int i = 0; i < 8; i++) Move(i % 2 == 0 ? .55f : -.55f, .045f);
            Check(frame.Pose.Action == Act.Dizzy && !touch.Rubbing, "rapid strokes");
            for (int i = 0; i < 7; ++i)
                Check(Move(2.3f, .1f) && frame.Pose.Action == Act.Dizzy, "dizzy ended on small overshoot");
            Check(!Move(8) && !touch.Active, "did not return to following");
        }

        var area = new RectangleF(center.X - 15, center.Y - 12, 30, 24);
        var pet = new Affection();
        var click = new PointerSample(center, Pressed: Buttons.Left);
        var duck = Options with { Pet = Species.Duck, Size = 36 };
        foreach (var action in new[] { Act.Sit, Act.Sleep })
        {
            float blink = action == Act.Sit ? .6f : 1;
            var pose = new Pose(action, Progress: 1, Blink: blink, Seated: 1, Resting: 0)
                { Drowsiness = action == Act.Sit ? blink : 0 };
            var nap = still with { Pose = pose };
            pet.TryStep(new(center + Vector2.UnitX * 58), area, nap, duck, 1, Tick, out _);
            for (int x = 57; x > 15; x--)
                Check(pet.TryStep(new(center + Vector2.UnitX * x), area, nap, duck, 1, Tick, out var waiting) &&
                      waiting.Pose.Action == action && waiting.Pose.Blink >= blink && waiting.Pose.Seated == 1,
                    "approaching a drowsy duck woke it or moved the target");
            pet.Reset();
        }
        bool Step(PointerSample sample, float dt = Tick) =>
            pet.TryStep(sample, area, still, Options, 1, dt, out _);
        Check(!Step(click with { Position = center + new Vector2(14, 11) }), "rectangle corner counted as head");
        Check(!Step(click with { Toy = true }) && !Step(click with { Wheel = 1 }), "interfered with toy or wheel");
        Check(!Step(new(center, Buttons.Left)), "acquired drag from another window");
        Check(Step(click) && pet.Touching && !pet.Rubbing, "missed click between samples");
        Check(Step(new(center + Vector2.UnitX * 32), .2f) && pet.Touching, "tap cancelled on release");
        Check(!Step(click with { Position = center + Vector2.One * 90 }), "captured unrelated click");
        Check(Step(click with { Held = Buttons.Left }), "missed hold");
        for (int i = 0; i < 48; i++) Check(Step(new(center, Buttons.Left), .1f) && pet.Touching, "dropped hold");
        for (int i = 0; i < 24; i++) Step(new(center), .1f);
        Check(!pet.Active, "kept holding after release");
        for (int i = 0; i < 12; i++)
        {
            var wiggle = new PointerSample(center + Vector2.UnitX * (i % 2 == 0 ? 8 : -8));
            pet.TryStep(wiggle, area, still, Options with { ReducedMotion = true }, 1, .04f, out var calm);
            Check(calm.Pose.Action != Act.Dizzy, "reduced motion ignored");
        }
    }

    private static void ContinuedPetting()
    {
        Vector2 center = new(-210, 256);
        var head = new RectangleF(center.X - 15, center.Y - 12, 30, 24);
        var origin = center + Vector2.UnitY * 54;
        var frame = new FollowerFrame(origin, new Pose(Act.Walk, Speed: 100), 0);
        var touch = new Affection();
        var slow = Options with { Pet = Species.Duck, Tempo = 50 };
        bool TickPet(float x, float dt, Buttons held = Buttons.None, Buttons pressed = Buttons.None)
        {
            var input = new PointerSample(center + Vector2.UnitX * x, held, pressed);
            return touch.TryStep(input, head, frame, slow, 2, dt, out frame);
        }

        Check(TickPet(0, .01f, pressed: Buttons.Left) && touch.Started, "missed a walking pet");
        for (int i = 0; i < 319; i++)
            Check(TickPet(0, .01f) && !touch.Started && frame.Origin == origin, "retriggered first tap");
        Check(frame.Pose.Progress > .99f && TickPet(0, .02f, pressed: Buttons.Left) && touch.Started &&
              frame.Pose.Progress == 0, "lost a fresh tap as the previous stroke expired");

        // At 200% DPI a slow hand can advance one physical pixel per sample.
        int rubs = 0;
        for (int i = 0; i < 800; i++)
        {
            float x = MathF.Round(7 * MathF.Sin(.035f * i));
            Check(TickPet(x, .01f) && frame.Pose.Action == Act.Pat && !touch.Started, "interrupted gentle rub");
            if (touch.Rubbing) ++rubs;
        }
        Check(rubs > 500, "missed one-pixel strokes");

        // Both endpoints miss the face, but each segment crosses it. Keep
        // recognizing new bursts even when a cycle ends between strokes.
        foreach (var held in new[] { Buttons.None, Buttons.Left })
        {
            touch.Reset();
            Check(TickPet(0, .05f, held, Buttons.Left) && touch.Started, "missed press");
            int dizzy = 0;
            for (int i = 0; i < 240; i++)
            {
                Check(TickPet(i % 2 == 0 ? 30 : -30, .05f, held), "lost fast stroke");
                if (!touch.Started) continue;
                Check(frame.Pose.Action == Act.Dizzy, "loop restarted tap feedback");
                ++dizzy;
            }
            Check(dizzy >= 2, "missed repeated fast strokes");
        }
    }

    private static void Gestures()
    {
        static Act Shake(int distance, bool reduced = false)
        {
            var follower = new Follower();
            var settings = Options with { ReducedMotion = reduced };
            var frame = follower.Step(default, settings, Tick);
            for (int i = 0; i < 4; ++i)
                frame = follower.Step(new(new Vector2((1 - i % 2) * distance, 0)), settings, .06f);
            return frame.Pose.Action;
        }
        Check(Shake(25) == Act.Purr && Shake(110) == Act.Tumble, "shake strength");
        Check(Shake(110, true) is not (Act.Tumble or Act.Purr), "reduced motion shake");

        var follower = new Follower();
        var roll = follower.Step(new(default, Wheel: -120), Options, Tick);
        Check(roll.Pose.Action == Act.Roll && roll.Pose.Direction == -1, "wheel direction");
        var next = follower.Step(new(default, Wheel: 12), Options, Tick);
        Check(next.Pose.Direction == -1 && next.Pose.Progress > 0, "wheel interrupted a revolution");
        int ticks = (int)MathF.Ceiling(Choreography.Duration(Act.Roll) / (.01f * Options.Tempo * Tick));
        for (int i = 0; i < ticks; i++) next = follower.Step(default, Options, Tick);
        Check(next.Pose.Action == Act.Roll && next.Pose.Direction == 1, "queued reversal");
        follower.Reset();
        Check(follower.Step(new(default, Busy: true), Options, Tick).Pose.Action == Act.Busy, "busy cursor");
        Check(follower.Step(new(default, Volume: true), Options, Tick).Pose.Action == Act.Speak, "volume event");

        follower.Reset();
        follower.Step(default, Options, Tick);
        for (int i = 1; i <= 12; i++) next = follower.Step(new(new Vector2(-4, -3) * i), Options, Tick);
        Check(next.Pose.Action == Act.Sniff, "slow brush through fur");
        follower.Step(new(new Vector2(160, 0)), Options, Tick);
        next = follower.Step(new(new Vector2(160, 0)), Options, Tick);
        Check(next.Pose.Action == Act.Pounce, "flick and stop");
    }

    private static void TempoAndInterruption()
    {
        var follower = new Follower();
        var slow = Options with { Tempo = 50 };
        var fast = Options with { Tempo = 150 };
        follower.Play(Act.Dance);
        FollowerFrame f = default;
        for (int i = 0; i < 60; i++) f = follower.Step(default, slow, Tick);
        float dance = Choreography.Duration(Act.Dance);
        Check(MathF.Abs(f.Pose.Progress * dance - .5f) < .001f, "slow demo timing");
        for (int i = 0; i < 60; i++) f = follower.Step(default, fast, Tick);
        Check(MathF.Abs(f.Pose.Progress * dance - 2) < .001f && follower.Playing, "tempo discontinuity");
        follower.Step(new(Vector2.UnitX * 20), slow, Tick);
        Check(!follower.Playing, "deliberate travel failed to interrupt demo");
        foreach (var settings in new[] { slow, fast })
        {
            follower.Play(Act.Groom);
            f = follower.Step(new(default, Pressed: Buttons.Middle), settings, Tick);
            Check(!follower.Playing && f.Pose.Action == Act.Both && f.Contact > 0, "missing immediate feedback");
            Check(follower.Step(default, settings, .1f).Contact == 1, "tempo delayed strike");
            follower.Play(Act.Sleep);
            f = follower.Step(new(default, Wheel: 120), settings, Tick);
            Check(!follower.Playing && f.Pose.Action == Act.Roll, "ignored wheel during demo");
        }
    }

    private static void ToyAndResume()
    {
        var follower = new Follower();
        FollowerFrame f = default;
        for (int i = 0; i < 8; ++i)
            f = follower.Step(new(Vector2.UnitX * (i % 2 * 110), Toy: true), Options, .06f);
        Check(f.Pose.Action is not (Act.Purr or Act.Tumble or Act.Pounce), "toy triggered shake");
        var toy = new PointerSample(new(450, 0), Toy: true);
        for (int i = 0; i < 180; i++) f = follower.Step(toy, Options, Tick);
        var body = f.Origin - Vector2.UnitY * 40;
        Check(MathF.Abs(Vector2.Distance(body, toy.Position) - 40) < .1f &&
              MathF.Sin(f.Pose.Heading) > .95f, "lost focus on toy");
        follower.Play(Act.Kick);
        follower.Step(new(Vector2.Zero, Toy: true), Options, Tick);
        Check(follower.Playing, "toy movement interrupted kick");
        foreach (var (act, impact) in new[] { (Act.Kick, .38f), (Act.Pounce, .68f) })
        {
            follower.Play(act);
            float dt = Choreography.Duration(act) / (Options.Tempo * .01f) / 100;
            for (int i = 0; i < 90; i++)
            {
                f = follower.Step(toy, Options, dt);
                if (i + 1 == MathF.Round(impact * 100)) Check(f.Contact == 1, $"missed {act} impact");
            }
            Check(f.Contact == 0, $"held on to toy after {act}");
            follower.Play(act);
            bool hit = false;
            var fast = Options with { Tempo = 150 };
            for (int i = 0; i < 16; i++)
                hit |= follower.Step(toy, fast, .05f).Contact == 1;
            Check(hit, $"20 fps skipped {act} contact at maximum tempo");
        }

        Vector2 ground = new(-580, 330);
        follower.Resume(ground, 1.5f);
        var held = new PointerSample(default, Buttons.Left, Buttons.Left);
        f = follower.Step(held, Options, Tick, 1.5f);
        Check(f.Origin == ground && !follower.Playing && f.Contact == 0, "excursion return snapped");
        f = follower.Step(held, Options, Tick, 1.5f);
        Check(Vector2.Distance(f.Origin, ground) is > 0 and < 40 && f.Contact == 0, "stale held button");
        follower.Step(default, Options, Tick, 1.5f);
        Check(follower.Step(held, Options, Tick, 1.5f).Pose.Action == Act.Left, "fresh click after return");
    }

    private static void Previews()
    {
        foreach (Act action in Enum.GetValues<Act>())
        {
            float duration = Choreography.Duration(action);
            var follower = new Follower();
            follower.Play(action);
            Check(follower.Step(default, Options, Tick).Pose.Action == action, $"tray demo {action}");
            for (int i = 0; i < 200; i++)
            {
                Pose p = Choreography.Preview(action, duration * i / 100, .5f);
                Check(p.Action == action && p.Progress is >= 0 and <= 1 && p.Heading == .5f &&
                      p.Blink is >= 0 and <= 1 && p.Twitch is >= 0 and <= 1 &&
                      p.Phase is >= 0 and <= MathF.Tau && p.Direction is -1 or 1, $"bad {action} preview");
                Check(p.Lift is >= 0 and <= 1 && (action == Act.Jump || p.Lift == 0), "unexpected flight");
            }
        }
        static Pose Jump(float seconds) => Choreography.Preview(Act.Jump, seconds * .8f, 0);
        Check(MathF.Abs(Choreography.Duration(Act.Jump) / .8f - .58f) < .0001f &&
            Jump(.09f).Lift == 0 && Jump(.28f).Lift > .999f && Jump(.47f).Lift == 0 &&
            MathF.Abs(Jump(.19f).Lift - .75f) < .001f &&
            MathF.Abs(Jump(.37f).Lift - .75f) < .001f, "jump lift timing");
        var rig = new Skeleton();
        rig.Solve(Species.Cat, Jump(.09f));
        float ready = rig.Chest.Y;
        rig.Solve(Species.Cat, Jump(.52f));
        Check(rig.Chest.Y < ready - 6 && rig.Feet.All(v => v.Y == 6), "missing landing compression");
    }
}
