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
        CheckAimedReach(rig);
        CheckCatReach(rig);
        CheckExpressions(rig);
        CheckSeatedSleep(rig);
        CheckTails(rig);
        CheckSprout(rig);
        CheckTentacles(rig);
        CheckHopAndFlight(rig);
        CheckGestures(rig);
        CheckTravel(rig);
        CheckWallContacts(rig);
        CheckGripTransitions(rig);
        CheckListening(rig);
        CheckPetting(rig);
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
                    float bone = pet == Species.Dog ? 3.55f : pet is Species.Mouse or Species.Fox ? 4 : 5;
                    for (int j = 0; j < rig.Tail.Length; j++)
                    {
                        Check(Inside(rig.Tail[j]) && rig.Tail[j].Y >= 5.99f, "tail outside view");
                        if (j > 0)
                            Check(Abs(Distance(rig.Tail[j], rig.Tail[j - 1]) - bone) < .001f,
                                $"{pet} tail changed length in {action}");
                    }
                    if (pet == Species.Octopus)
                        for (int j = 0; j < 8; j++)
                        {
                            Check(Inside(rig.Arms[j]) && Inside(rig.Elbows[j]) && Inside(rig.Wrists[j])
                                && Inside(rig.Tips[j]) && rig.Tips[j].Y >= 5.99f, "tentacle outside view");
                            if (j < 4) Check(rig.Tips[j] == rig.Feet[j], $"arm and cursor targets diverged on {action} frame {i}, limb {j}: {rig.Tips[j]} vs {rig.Feet[j]}");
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
        rig.Solve(Species.Cat, walk with { Phase = MathF.Tau / 4 });
        Check(Distance(start - 15 * UnitZ, rig.Feet[0]) < .01f, "sliding planted paw");
        Check(rig.Feet[1].Y > 10, "opposite paw must swing");
        rig.Solve(Species.Cat, walk with { Heading = PI / 2 });
        Check(Abs(rig.Feet[0].X - start.Z) < .01f && Abs(rig.Feet[0].Z + start.X) < .01f, "quarter turn");
        rig.Solve(Species.Cat, walk with { Phase = MathF.Tau });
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
            rig.Solve(species, new(Act.Drag, Time: 3, Phase: .75f * MathF.Tau, Speed: 100));
            Check(rig.Feet[0] == a && rig.Feet[1] == b, "drag anchors both front paws");
            if (species == Species.Cat) Check(rig.Feet[2].Y > rig.Feet[3].Y, "rear paws walk during drag");
        }
    }

    static void CheckExpressions(Skeleton rig)
    {
        rig.Solve(Species.Cat, new(Act.Lie, Progress: 1));
        Check(rig.Lid == 0 && rig.Head.Y < 40 && rig.Feet[0].Z > 35, "manual lie-down");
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

    static void CheckSeatedSleep(Skeleton rig)
    {
        foreach (var pet in Roster.Companions)
        {
            void Sample(Pose pose) => rig.Solve(pet.Pet, pose, pet.Breed);
            Sample(new(Act.Sit, Progress: 1));
            var seated = rig.Head;
            Sample(new(Act.Yawn, Progress: .5f));
            Check(rig.Seat == 1 && rig.Mouth > .9f && rig.Head.Y >= seated.Y, $"{pet.Name} yawn");
            Sample(new(Act.Yawn, Progress: 1));
            Check(rig.Head == seated, $"{pet.Name} did not settle after yawning");
            Sample(new(Act.Sleep));
            var head = rig.Head;
            var paws = rig.Feet.ToArray();
            Check(rig.Seat == 1 && rig.Lid == 1 && seated.Y - head.Y is > 0 and < 6,
                $"{pet.Name} lost its seated posture while sleeping");
            foreach (var lead in new[] { Act.Sit, Act.Yawn })
            {
                Sample(new Pose(lead, Progress: 1, Seated: 1, Resting: 0, Beat: 1) { Drowsiness = 1 });
                Check(rig.Head == head && rig.Feet.SequenceEqual(paws) && rig.Lid == 1,
                    $"{pet.Name} snapped between {lead} and sleep");
            }
            Sample(new(Act.Wake));
            Check(rig.Head == head && rig.Feet.SequenceEqual(paws) && rig.Lid == 1,
                $"{pet.Name} snapped at the start of wake");
            Sample(new(Act.Wake, Progress: 1));
            Check(rig.Seat == 0 && rig.Lid == 0 && rig.Doze == 0, $"{pet.Name} did not wake up");

            var nod = new Pose(Act.Sit, Progress: 1, StrideDistance: 24, Seated: 1, Resting: 0)
                { Drowsiness = .4f };
            Sample(nod);
            var halfway = rig.Head;
            Sample(nod with { Action = Act.Wake, Progress = 0, Blink = .4f });
            Check(rig.Head == halfway && rig.Lid == .4f, $"{pet.Name} jumped on an interrupted nod");

            var sleep = new Pose(Act.Sleep, Progress: 1);
            Sample(sleep with { Time = 1, Seated = 1, Resting = 0, Twitch = 1, Gaze = 1 });
            Check(rig.Head.Y - head.Y is > .45f and < 1 && rig.Feet.SequenceEqual(paws),
                $"{pet.Name} missed a breath or moved its paws in sleep");
            if (pet.Pet == Species.Octopus)
                Check(rig.Tips.All(tip => tip.Y == 6), $"{pet.Name} kept paddling in sleep");
            Sample(sleep with { Time = 1, ReducedMotion = true });
            Check(rig.Head == head && rig.Feet.SequenceEqual(paws), $"{pet.Name} moved in reduced motion");
        }
    }

    static void CheckAimedReach(Skeleton rig)
    {
        foreach (var pet in Enum.GetValues<Species>())
        {
            var hold = new Pose(Act.Drag, Progress: 1, AimY: -42);
            rig.Solve(pet, hold);
            var a = rig.Feet[0];
            var b = rig.Feet[1];
            if (pet is Species.Cat or Species.BlackCat)
                Check(Max(a.Y, b.Y) < rig.Chest.Y && rig.Chest.Y < rig.Hip.Y, $"{pet} reared up to reach");
            else
                Check(ProjectedHeight((a + b) * .5f) > 69, $"{pet} did not reach overhead");
            Check(a.X + 8 < b.X && Distance(a, b) < 21, $"{pet} lost the two-handed grip");
            Check(rig.Feet[2].Y >= 6 && rig.Feet[3].Y >= 6, $"{pet} lost its footing");
            rig.Solve(pet, hold with { Action = Act.Both, Progress = .55f });
            Check(Distance(a, rig.Feet[0]) < .01f && Distance(b, rig.Feet[1]) < .01f,
                $"{pet} snapped when the drag released");
            for (int i = 0; i < 16; i++)
            {
                float angle = i * MathF.Tau / 16;
                var aim = hold with { AimX = 400 * Sin(angle), AimY = 400 * Cos(angle), Heading = angle };
                rig.Solve(pet, aim);
                for (int j = 0; j < 2; j++)
                {
                    float extent = Distance(rig.Roots[j], rig.Feet[j]);
                    Check(extent <= (pet == Species.Octopus ? 74.1f : 47.1f), $"{pet} overextended to {extent}");
                    float chain = Distance(rig.Roots[j], rig.Knees[j]) + Distance(rig.Knees[j], rig.Feet[j]);
                    float limit = pet switch
                    {
                        Species.Octopus => 75, Species.Bean => 56,
                        Species.Mouse or Species.Hedgehog => 44, _ => 51
                    };
                    Check(chain <= limit + .1f, $"{pet} stretched the elbow to {chain}");
                    Check(rig.Feet[j].Y >= 5.99f, $"{pet} reached through the ground");
                    if (pet == Species.Octopus)
                        Check(rig.Tips[j] == rig.Feet[j], "Inky's suction cups lost the grip");
                }
            }
        }
    }

    static void CheckCatReach(Skeleton rig)
    {
        foreach (var pet in new[] { Species.Cat, Species.BlackCat })
        foreach (var action in new[] { Act.Left, Act.Right, Act.Drag })
        foreach (int aim in new[] { -42, 0, 42 })
        for (int step = 0; step < 24; step++)
        {
            rig.Solve(pet, new(action, Progress: .43f, Heading: step * MathF.Tau / 24,
                AimX: aim, AimY: -42));
            for (int i = 0; i < 2; i++)
            {
                if (rig.HandReach(i) == 0) continue;
                var shoulder = rig.Roots[i];
                var elbow = rig.Knees[i];
                var paw = rig.Feet[i];
                Check(shoulder.Y <= rig.Chest.Y && Distance(shoulder, rig.Chest) < 17,
                    "reaching shoulder left the chest");
                Check(Clear(shoulder, elbow) && Clear(elbow, paw),
                    $"foreleg crossed the skull during {action} at {step * 15} degrees, aim {aim}");
                if (step == 0)
                    Check(ProjectedHeight(paw - rig.Head) < -24, "frontal catch covered the eyes");
            }
        }

        bool Clear(Vector3 a, Vector3 b)
        {
            var bone = b - a;
            float t = Math.Clamp(Dot(rig.Head - a, bone) / bone.LengthSquared(), 0, 1);
            return Distance(rig.Head, a + t * bone) > 21;
        }
    }

    static void CheckTails(Skeleton rig)
    {
        var run = new Pose(Act.Run, Time: .37f, Phase: 1.1f, Speed: 440, Turn: .32f) { TailTurn = -.65f };
        foreach (var pet in new[] { Species.Cat, Species.BlackCat, Species.Dog, Species.Fox, Species.Mouse })
        {
            rig.Solve(pet, run);
            var tail = rig.Tail.ToArray();
            rig.Solve(pet, run with { Heading = 1.27f });
            for (int i = 0; i < tail.Length; i++)
                Check(Distance(rig.Tail[i], Transform(tail[i], rig.BodyRotation)) < .002f,
                    $"{pet} tail turned in screen space");
            rig.Solve(pet, run with { TailTurn = .65f });
            Check(rig.Tail[0] == tail[0] && Distance(rig.Tail[1], tail[1]) < .05f &&
                rig.Tail[^1].X > tail[^1].X + 12, $"{pet} tail did not trail the hip");
            rig.Solve(pet, run);
            Check(rig.Tail.SequenceEqual(tail), $"{pet} retained a previous tail sample");

            var sit = new Pose(Act.Sit, Progress: .8f);
            rig.Solve(pet, sit);
            var tip = rig.Tail[^1];
            rig.Solve(pet, sit with { Twitch = 1 });
            Check(tip.Y < 12 && Distance(tip, rig.Tail[^1]) > 1, $"{pet} seated curl or twitch");

            var late = run with { Time = 1234, Speed = 280 };
            rig.Solve(pet, late);
            tip = rig.Tail[^1];
            rig.Solve(pet, late with { Speed = 280.1f });
            Check(Distance(tip, rig.Tail[^1]) < .25f, $"{pet} retimed its entire wag after a speed change");
            rig.Solve(pet, new Pose(ReducedMotion: true));
            tip = rig.Tail[^1];
            rig.Solve(pet, new Pose(Time: 4, Phase: 2, Turn: 1, Twitch: 1, ReducedMotion: true) { TailTurn = 1 });
            Check(tip == rig.Tail[^1], $"{pet} wagged during reduced motion");
        }

        var follower = new Follower(8);
        var options = new Preferences { Size = 100 };
        bool leads = false, settles = false;
        for (int i = 0; i <= 90; i++)
        {
            var pose = follower.Step(new(new Vector2(4 * i, 0)), options, 1f / 60).Pose;
            leads |= pose.Turn > .2f && pose.TailTurn < pose.Turn - .1f;
            settles |= leads && Abs(pose.Turn) < .05f && pose.TailTurn > .06f;
        }
        Check(leads && settles, "tail snapped to the body during a turn");
        follower.Reset();
        Check(follower.Step(default, options, 0).Pose.TailTurn == 0, "stale tail turn after reset");
    }

    static void CheckSprout(Skeleton rig)
    {
        var bound = new Pose(Act.Bound, Phase: .085f * MathF.Tau, Speed: 420);
        rig.Solve(Species.Bean, bound);
        float low = rig.Head.Y;
        Check(rig.Squash.Y < .8f && rig.Squash.X > 1, "sprout compresses before takeoff");
        rig.Solve(Species.Bean, bound with { Phase = .27f * MathF.Tau });
        Check(rig.Squash.Y > 1.15f && rig.Squash.X < 1, "sprout stretches on release");
        rig.Solve(Species.Bean, bound with { Phase = .6f * MathF.Tau });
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
            rig.Solve(Species.Octopus, new(Act.Walk, Phase: frame * MathF.Tau / 32, Speed: 120));
            int raised = 0;
            for (int i = 0; i < 8; i++)
            {
                if (rig.Tips[i].Y <= 7) continue;
                Check(Distance(rig.Arms[i], rig.Tips[i]) < 35, "short paddling arm");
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
        var hop = new Pose(Act.Walk, Phase: .16f * MathF.Tau, Speed: 120);
        rig.Solve(Species.Rabbit, hop);
        float start = rig.Feet[2].Z, crouch = rig.Hip.Y;
        rig.Solve(Species.Rabbit, hop with { Phase = .24f * MathF.Tau });
        Check(Abs(start - rig.Feet[2].Z - 4.8f) < .01f && rig.Feet[2].Y == 6 && rig.Feet[3].Y == 6,
            "rabbit pushes from planted hind pair");
        rig.Solve(Species.Rabbit, hop with { Phase = .68f * MathF.Tau });
        Check(rig.Hip.Y > crouch + 12 && rig.Feet.All(v => v.Y > 9), "rabbit flight");
        foreach (var bird in new[] { Species.Finch, Species.Bird, Species.Duck, Species.Aviator })
        {
            float period = bird is Species.Finch or Species.Bird ? PI : MathF.Tau;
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

    static float ProjectedHeight(Vector3 joint) => .927f * joint.Y - .375f * joint.Z;

    static void CheckTravel(Skeleton rig)
    {
        foreach (var pet in Enum.GetValues<Species>())
        {
            var mode = Personality.For(pet).Travel;
            var action = mode switch
            {
                TravelMode.Hop => Act.Jump,
                TravelMode.Fly => Act.Run,
                _ => Act.Walk
            };
            float crest = pet switch
            {
                Species.Bean => 64,
                Species.Rabbit => 57,
                Species.Cat or Species.BlackCat or Species.Fox => 48,
                _ => 39
            };
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i <= 48; i++)
                {
                    float p = i / 48f;
                    float t = Max(0, (p - .16f) / .84f);
                    float lift = action == Act.Jump ? 4 * t * (1 - t) : Min(1, 8 * Min(p, 1 - p));
                    var pose = new Pose(action, p, p, side * 1.32f, p * MathF.Tau * 3, 260,
                        Direction: side, Lift: lift, Travel: mode);
                    rig.Solve(pet, pose);
                    Check(ProjectedHeight(rig.Head) + crest < 136, "travel headroom");
                    foreach (var point in rig.Tail)
                        Check(Abs(point.X) < 99 && ProjectedHeight(point) is > -59 and < 134, "travel tail bounds");
                    foreach (var point in rig.Feet)
                        Check(Abs(point.X) < 95 && ProjectedHeight(point) is > -54 and < 126, "travel limb bounds");
                    if (mode == TravelMode.Fly)
                        Check((lift < 1 || rig.Flight == 1) && (lift > 0 || rig.Flight == 0), "flight envelope");
                }
        }
        var fly = new Pose(Act.Run, Travel: TravelMode.Fly, Lift: 1, Phase: MathF.Tau * .28f);
        rig.Solve(Species.Finch, fly);
        float top = rig.Feet[0].Y;
        rig.Solve(Species.Finch, fly with { Phase = MathF.Tau * .78f });
        Check(top - rig.Feet[0].Y > 40 && rig.Feet[2].Y > 16, "one wingbeat per flight cycle");
        rig.Solve(Species.Bean, new(Act.Jump, Progress: .09f, Travel: TravelMode.Hop));
        Check(rig.Flight == 0 && rig.Squash.Y < .78f, "sprout winds up");
        rig.Solve(Species.Bean, new(Act.Jump, Progress: .24f, Travel: TravelMode.Hop, Lift: .34f));
        Check(rig.Squash.Y > 1.19f, "sprout springs up");
    }

    static void CheckWallContacts(Skeleton rig)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var wall = new Pose(Act.Walk, Heading: side * 1.32f, Phase: .1f * MathF.Tau, Speed: 250,
                Direction: side, Travel: TravelMode.Climb, Lift: 1);
            rig.Solve(Species.Cat, wall);
            var planted = rig.Feet[0];
            rig.Solve(Species.Cat, wall with { Phase = .35f * MathF.Tau });
            Check(Abs(planted.X - side * 34) < .01f && Abs(planted.X - rig.Feet[0].X) < .01f,
                "claw stays against wall");
            Check(Abs(ProjectedHeight(planted - rig.Feet[0]) - 18) < .01f, "claw slip during pull");
            rig.Solve(Species.Cat, wall with { Phase = .6f * MathF.Tau });
            Check(Abs(rig.Feet[1].X - planted.X) < .01f && Abs(rig.Feet[0].X) < 33, "alternating grip");
            rig.Solve(Species.Penguin, wall with { Travel = TravelMode.Scramble });
            Check(rig.Feet[0].Y > 60 && rig.Feet[2].Y < 40, "flipper scramble");
            foreach (float heading in new[] { .95f, 1.32f })
            {
                var grip = wall with { Travel = TravelMode.Grip, Heading = side * heading };
                var contacts = new HashSet<int>();
                for (int i = 0; i < 64; i++)
                {
                    rig.Solve(Species.Octopus, grip with { Phase = MathF.Tau * i / 64 });
                    int anchored = 0;
                    int tucked = 0;
                    for (int arm = 0; arm < 8; arm++)
                    {
                        Vector3 tip = rig.Tips[arm];
                        if (Abs(tip.X - side * 27) < .01f)
                        {
                            contacts.Add(arm);
                            anchored++;
                        }
                        if (Distance(rig.Head, tip) < 36) tucked++;
                    }
                    Check(anchored is 1 or 2 && tucked >= 5, "Inky alternates one or two short holds");
                    Check(Transform(UnitZ, rig.HeadRotation).Z > .8f, "look out from the wall");
                }
                Check(contacts.Count == 4, "both front and side arms take turns");
                rig.Solve(Species.Octopus, grip);
                float start = ProjectedHeight(rig.Tips[0]);
                rig.Solve(Species.Octopus, grip with { Phase = MathF.Tau * .25f });
                Check(Abs(start - ProjectedHeight(rig.Tips[0]) - 53 * .15f) < .01f, "Inky's planted grip slipped");
            }
        }
    }

    static void CheckGripTransitions(Skeleton rig)
    {
        var walk = new Pose(Act.Walk, Time: .5f, Heading: .22f, Phase: MathF.Tau / 4, Speed: 80);
        rig.Solve(Species.Octopus, walk);
        var tips = rig.Tips.ToArray();
        var head = rig.Head;
        rig.Solve(Species.Octopus, walk with { Travel = TravelMode.Grip, Lift = .001f });
        Check(Distance(head, rig.Head) < .01f, "grip entry dropped mantle sway");
        for (int i = 0; i < tips.Length; i++)
            Check(Distance(tips[i], rig.Tips[i]) < .01f, "grip entry dropped a paddle stroke");

        // In free space an upward flick rotates Inky and keeps all eight
        // arms paddling. The curiosity gesture still plays at the stop.
        var options = new Preferences { Pet = Species.Octopus, Size = 100 };
        foreach (int fps in new[] { 30, 60, 120 })
        {
            var follower = new Follower(53);
            var previous = new Pose();
            bool turned = false, sniffed = false;
            for (int i = 0; i < 3 * fps; i++)
            {
                float t = Math.Clamp((float)i / fps - 1, 0, .65f);
                var pointer = new PointerSample(new(500, 920 - 1100 * t));
                var pose = follower.Step(pointer, options, 1f / fps).Pose;
                Check(pose.Travel == TravelMode.Ground && pose.Lift == 0, "flick seized a nonexistent wall");
                turned |= pose.Speed > 100 && Cos(pose.Heading) < -.95f;
                sniffed |= pose.Action == Act.Sniff;
                rig.Solve(Species.Octopus, pose);
                if (i > 0)
                {
                    Check(Abs(IEEERemainder(pose.Heading - previous.Heading, MathF.Tau)) <= 12.01f / fps,
                        "mantle snapped around");
                    Check(Abs(IEEERemainder(pose.Phase - previous.Phase, MathF.Tau)) <= 3.21f * MathF.Tau / fps,
                        "paddles lost the stroke phase");
                    for (int arm = 0; arm < tips.Length; arm++)
                        Check(Distance(tips[arm], rig.Tips[arm]) < 800f / fps,
                            $"arm {arm} skipped a stroke at {fps} Hz");
                }
                rig.Tips.CopyTo(tips, 0);
                previous = pose;
            }
            Check(turned && sniffed, "flick should turn then sniff");
        }
    }

    static void CheckListening(Skeleton rig)
    {
        var pulse = new Pose(Act.Idle, Time: .5f, Listening: true);
        rig.Solve(Species.Cat, pulse);
        var head = rig.Head;
        var ear = rig.Ear;
        var paw = rig.Feet[0];
        rig.Solve(Species.Cat, pulse with { Beat = 1 });
        Check(rig.Head.Y < head.Y - 3 && rig.Ear > ear && rig.Feet[0] == paw, "grounded listening nod");
        rig.Solve(Species.Cat, pulse with { ReducedMotion = true });
        var quiet = rig.Head;
        rig.Solve(Species.Cat, pulse with { Beat = 1, ReducedMotion = true });
        Check(rig.Head == quiet && rig.Ear == 0 && rig.Feet[0] == paw, "reduced listening motion");
    }

    static void CheckPetting(Skeleton rig)
    {
        foreach (var pet in Enum.GetValues<Species>())
        {
            rig.Solve(pet, default);
            Vector3 center = rig.Head;
            rig.Solve(pet, new(Act.Pat, Progress: .5f, Direction: -1, Gaze: -.8f));
            Check(rig.Head.X < 0 && rig.Blush == 1 && rig.Lid == 1, "lean into the left stroke");
            rig.Solve(pet, new(Act.Pat, Progress: .5f, Gaze: .8f));
            Check(rig.Head.X > 0, "lean into the right stroke");
            for (int i = 0; i <= 48; i++)
            {
                float p = i / 48f;
                rig.Solve(pet, new(Act.Pat, Progress: p, Gaze: 1));
                Check(Distance(rig.Head, center) < 10, "pat moved outside the stroke");
                rig.Solve(pet, new(Act.Dizzy, Progress: p));
                Check(Distance(rig.Head, center) < 18 && rig.Blush == 0, "wobble stays near center");
            }
            Check(Distance(rig.Head, center) < .01f && rig.Lid == 0, "dizzy recovery");
            rig.Solve(pet, new(Act.Dizzy, Progress: .28f, ReducedMotion: true));
            Check(Distance(rig.Head, center) < 2, "reduced wobble");
            rig.Solve(pet, new(Act.Pat, Progress: 1));
            Check(Distance(rig.Head, center) < .01f && rig.Blush == 0, "gentle stroke settles");
        }
    }
}
