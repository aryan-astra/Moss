using System.Drawing;
using System.Numerics;
using Moss.Core;
using static Moss.Core.Choreography;

public static class OutingChecks
{
    static readonly Rectangle Work = new(-1600, -900, 1600, 900);
    static readonly Vector2 Start = new(-1370, -480);
    const float Tick = .125f;

    public static void Run()
    {
        Visits();
        LosingSupport();
        Tour(false);
        Tour(true);
        foreach (var pet in Enum.GetValues<Species>())
        {
            BuildAndReturn(pet, 1f / 120, false, Start);
            BuildAndReturn(pet, .25f, false, new(-150, -310));
            BuildAndReturn(pet, Tick, true, Start);
            Doorway(pet);
        }
        InterruptAndPack();
        DisplayChanges();
    }

    static void LosingSupport()
    {
        var area = new Rectangle(-1600, -900, 1600, 900);
        var upper = WindowSurface.Wrap([new(-1220, -570, 880, 570)]);
        var lower = WindowSurface.Wrap([new(-1020, -240, 620, 240)]);
        foreach (float scale in new[] { .56f, 1, 2.25f })
        foreach (var species in Enum.GetValues<Species>())
        foreach (bool reduced in new[] { false, true })
        {
            var options = new Preferences { Pet = species, ReducedMotion = reduced };
            Vector2 start = new(-720, -570 - 6 * scale), end = new(-720, -240 - 6 * scale);
            var visit = new Outing();
            visit.Start(Activity.Perch, start, area, scale, options, start, upper);
            Check(visit.Resting && visit.WatchingWindows, "missed a resting window");
            Check(!visit.RefreshWindows([upper[0], lower[0]]), "unrelated window woke pet");
            Check(visit.RefreshWindows(lower) && !visit.Resting, "lost support without recovery");
            Check(Vector2.Distance(visit.Step(0).Origin, start) < .001f, "slip snapped away from perch");
            bool fly = Personality.For(species).Travel == TravelMode.Fly;
            int landings = 0;
            FollowerFrame frame = visit.Step(0);
            for (int i = 0; visit.Active && i < 720; ++i)
            {
                var prior = frame;
                frame = visit.Step(1f / 120);
                if (i % 40 == 0) Check(!visit.RefreshWindows(lower), "fall restarted");
                var pose = frame.Pose;
                if (pose.Action == Act.Land && prior.Pose.Action != Act.Land) landings++;
                if (landings == 0) Check(frame.Origin.Y >= prior.Origin.Y - .001f, "slip jumped upward");
                if (reduced) Check(pose.ReducedMotion && pose.Lift == 0 && pose.Action is Act.Walk or Act.Idle,
                    "bounced in reduced motion");
                else if (pose.Lift > 0) Check(fly ? pose.Travel == TravelMode.Fly : pose.Action == Act.Jump,
                    "wrong species recovery");
                Check(frame.Origin.Y <= end.Y + .001f, "fell through lower surface");
            }
            Check(!visit.Active && !visit.WatchingWindows && frame.Origin == end &&
                landings == (reduced ? 0 : 1), "slip missed its landing or follow handoff");
        }

        var trip = new Outing();
        trip.Start(Activity.Perch, new(-1400, -12), area, 1, new Preferences(), new(-720, -576), upper);
        var climb = Until(trip, Act.Walk, 1f / 120);
        for (int i = 0; i < 30; i++) climb = trip.Step(1f / 60);
        Check(climb.Pose.Travel == TravelMode.Climb, "test never reached window side");
        Check(trip.RefreshWindows([upper[0] with { LeftDepth = 15 }]), "climbed an occluded wall");
        Check(Vector2.Distance(trip.Step(0).Origin, climb.Origin) < .001f, "grip loss changed origin");
        for (int i = 0; i < 500 && trip.Active; i++) trip.Step(1f / 60);
        Check(!trip.Active && trip.Ground.Y == -12, "failed to regain desktop floor");
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Outing: {message}");
    }

    static FollowerFrame Until(Outing outing, Act action, float dt = Tick)
    {
        for (int i = 0; i * dt < 30 && outing.Active; ++i)
        {
            var frame = outing.Step(dt);
            Check(frame.Origin == outing.Ground && frame.Contact == 0, "lost ground or latched to pointer");
            if (frame.Pose.Action == action) return frame;
        }
        throw new InvalidOperationException($"Outing: never reached {action} during {outing.Current}");
    }

    static void Visits()
    {
        var outing = new Outing();
        const float scale = .75f;
        foreach (var kind in new[] { Activity.TopLeft, Activity.TopRight, Activity.BottomLeft, Activity.BottomRight })
        {
            outing.Start(kind, Start, Work, scale, false);
            Check(outing.Active && !outing.Resting && outing.Current == kind, "incorrect corner departure");
            var wave = Until(outing, Act.Wave);
            Check(outing.Resting && wave.Origin == Excursion.Corner(Work, scale, kind), "wrong corner");
            CheckRest(outing, wave.Origin);
        }
        Vector2 ledge = new(-1040, -375);
        outing.Start(Activity.Perch, Start, Work, scale, false, ledge);
        Check(Until(outing, Act.Sniff).Origin == ledge && outing.Resting, "missed window ledge");
        outing.Start(Activity.Perch, Start, Work, scale, false);
        var fallback = Until(outing, Act.Sniff).Origin;
        Check(fallback.X == Work.Left + Work.Width * .5f &&
            fallback.Y == Excursion.Corner(Work, scale, Activity.TopLeft).Y, "missed top-center fallback");
        CheckRest(outing, fallback);
        Rectangle[] windows = [new(-1180, -369, 540, 360)];
        outing.Start(Activity.Perch, new(-1310, -12), Work, 1, false, ledge, Species.Octopus, windows);
        bool attached = false;
        for (int i = 0; i < 180 && !outing.Resting; ++i)
        {
            var frame = outing.Step(Tick);
            attached |= frame.Pose.Travel == TravelMode.Grip && Math.Abs(frame.Origin.X + 1213) < 1;
        }
        Check(attached && outing.Ground == ledge && outing.Resting, "did not forward species or window geometry");
        CheckRest(outing, ledge);
        Check(outing.Active && outing.Current == Activity.Perch, "abandoned perch without a command");
    }

    static void CheckRest(Outing outing, Vector2 point)
    {
        var sitting = Until(outing, Act.Sit);
        Check(sitting.Origin == point && outing.Resting, "moved while sitting");
        for (int i = 0; i * Tick < 10 && sitting.Pose.Action == Act.Sit; i++)
        {
            var next = outing.Step(Tick);
            Check(next.Origin == point && next.Pose.Action is Act.Sit or Act.Sleep &&
                next.Pose.Seated >= sitting.Pose.Seated && next.Pose.Resting == 0, "lost seat during visit");
            if (next.Pose.Action == Act.Sleep)
                Check(sitting.Pose.Seated == 1 && sitting.Pose.Drowsiness > 0 &&
                    sitting.Pose.Blink >= sitting.Pose.Drowsiness, "fell asleep without getting drowsy");
            sitting = next;
        }
        float previous = 0;
        for (int i = 0; i * Tick < Duration(Act.Sleep) * 3; i++)
        {
            var frame = outing.Step(Tick);
            Check(frame.Origin == point && frame.Pose.Action == Act.Sleep && frame.Pose.Gaze == 0 &&
                frame.Pose.Progress >= previous && frame.Pose.Blink == 1 &&
                frame.Pose.Seated == 1 && frame.Pose.Resting == 0, "sleeping pet lost its seat or woke");
            previous = frame.Pose.Progress;
        }
    }

    static void Tour(bool reduced)
    {
        var outing = new Outing();
        outing.Start(Activity.Roam, Start, Work, 1, reduced);
        Activity[] corners = [Activity.BottomLeft, Activity.TopLeft, Activity.TopRight, Activity.BottomRight];
        Act[] gestures = [Act.Sniff, Act.Wave, Act.Shake, Act.Groom];
        int index = 0;
        Act previous = Act.Idle;
        for (int i = 0; i * Tick < 60 && outing.Active; i++)
        {
            Check(!outing.Resting, "tour parked before completion");
            var frame = outing.Step(Tick);
            var act = frame.Pose.Action;
            if (reduced)
                Check(frame.Pose.ReducedMotion && act is Act.Walk or Act.Idle or Act.Sit &&
                    frame.Pose.Lift == 0 && frame.Pose.Gaze == 0 && frame.Pose.Twitch == 0,
                    "reduced tour used a leap or greeting");
            if (previous != act && (act == Act.Sit || gestures.Contains(act)))
            {
                Check(index < corners.Length && act == (reduced ? Act.Sit : gestures[index]) &&
                    frame.Origin == Excursion.Corner(Work, 1, corners[index]), "wrong tour stop or greeting");
                index++;
            }
            previous = act;
        }
        Check(index == 4 && !outing.Active && outing.Current == Activity.Follow, "tour did not return to follow");
    }

    static void BuildAndReturn(Species pet, float dt, bool reduced, Vector2 from)
    {
        var outing = new Outing();
        List<(SoundCue Cue, float Time)> sounds = [];
        float time = 0, began = -1;
        outing.Sound += cue => sounds.Add((cue, time));
        outing.Start(Activity.Home, from, Work, 1, reduced, pet: pet);
        Check(outing.Current == Activity.Build && outing.Progress == 0, "missing house did not start construction");
        Vector2 door = outing.Door;
        float side = from.X < -800 ? -1 : 1;
        Vector2 site = door - Vector2.UnitX * (side * 137);
        bool foraged = false, gathered = false, shaped = false;
        var (place, cue) = pet switch
        {
            Species.Cat => (Act.Both, SoundCue.Drop),
            Species.BlackCat => (Act.Both, SoundCue.Sparkle),
            Species.Bean => (Act.Wave, SoundCue.Sparkle),
            Species.Bird => (Act.Build, SoundCue.Flutter),
            Species.Finch => (Act.Wave, SoundCue.Flutter),
            Species.Octopus => (Act.Both, SoundCue.Pop),
            Species.Rabbit or Species.Fox => (Act.Both, SoundCue.Drag),
            Species.Penguin or Species.Bear => (Act.Kick, SoundCue.Drop),
            Species.Duck => (Act.Wave, SoundCue.Pop),
            Species.Hedgehog => (Act.Both, SoundCue.Flutter),
            _ => (Act.Build, SoundCue.Wood)
        };
        while (outing.Progress < 1 && time < 45)
        {
            float before = outing.Progress;
            time += dt;
            var frame = outing.Step(dt);
            Check(outing.Progress >= before && outing.Progress <= 1 && frame.Origin == outing.Ground,
                "lost material or detached during construction");
            if (outing.Progress == 0)
            {
                Check(sounds.Count == 0, "construction cues during travel");
                continue;
            }
            if (began < 0) began = time - dt;
            if (outing.Progress == 1) break;
            Check(!outing.Resting && frame.Pose.ReducedMotion == reduced, "incorrect construction state");
            if (reduced)
                Check(frame.Origin == site && frame.Pose.Action == Act.Sit, "reduced builder ran or leapt");
            else
            {
                float away = (site.X - frame.Origin.X) * side;
                Check(away >= -.01f && away <= 126, "foraged through the house");
                foraged |= away > 30;
                gathered |= away > 30 && frame.Pose.Action is Act.Sniff or Act.Pounce or Act.Shake or Act.Drag or Act.Stretch;
                shaped |= frame.Origin == site && frame.Pose.Action == place && frame.Pose.Direction == side;
            }
        }
        Check(reduced || (foraged && gathered && shaped), $"missing material run or placement for {pet}");
        float cycle = 3.1f / MathF.Sqrt(Personality.For(pet).Speed);
        Check(outing.Progress == 1 && Math.Abs(time - began - 3 * cycle) <= dt + .002f, "build duration");
        int k = 0;
        for (int i = 0; i < 3; i++)
        {
            Expect(SoundCue.Grab, i + .34f);
            Expect(SoundCue.Drop, i + .61f);
            if (place == Act.Build)
            {
                Expect(cue, i + .62f + .38f * .35f);
                Expect(cue, i + .62f + .38f * .8f);
            }
            else Expect(cue, i + .62f + .38f * .42f);
        }
        Expect(SoundCue.Complete, 3);
        while (outing.Current == Activity.Build && time < 50) { outing.Step(dt); time += dt; }
        Check(outing.Current == Activity.Home && outing.Progress == 1, "builder never went home");
        Vector2 inside = door - Vector2.UnitY * Outing.BedHeight(pet);
        CheckRest(outing, inside);
        Check(outing.Inside == 1 && sounds[k++].Cue == SoundCue.Enter, "did not enter after construction");
        outing.Stop();
        Check(!outing.Active && !outing.Resting && outing.Progress == 1 && outing.Inside == 0,
            "ordinary stop packed a finished house or left the foreground visible");
        outing.Start(Activity.Home, Start, Work, 1, reduced, pet: pet);
        Check(outing.Current == Activity.Home && outing.Door == door, "returning rebuilt the house");
        CheckRest(outing, inside);
        Check(outing.Inside == 1 && sounds[k++].Cue == SoundCue.Enter, "missing second entry");
        Check(outing.LeaveHome() && outing.Leaving && !outing.Resting, "no wakeup");
        bool woke = false;
        float seat = 1;
        for (int i = 0; i < 180 && outing.Active; ++i)
        {
            float depth = outing.Inside;
            var last = outing.Ground;
            Check(outing.LeaveHome(), "second request cancelled the exit");
            var frame = outing.Step(1f / 60);
            if (frame.Pose.Action == Act.Wake)
            {
                woke = true;
                Check(frame.Pose.Resting == 0 && frame.Pose.Seated <= seat && seat - frame.Pose.Seated < .06f,
                    "snapped upright while waking");
                seat = frame.Pose.Seated;
            }
            Check(frame.Origin == outing.Ground && Vector2.Distance(last, frame.Origin) < 5 &&
                outing.Inside <= depth && outing.Inside >= 0, "exit snapped back through the opening");
        }
        Check(!outing.Active && !outing.Leaving && outing.Inside == 0 && outing.Progress == 1 &&
            !outing.LeaveHome() && woke != reduced && (reduced || seat < .01f) &&
            Math.Abs(outing.Ground.X - door.X) > 35 &&
            sounds[k++].Cue == SoundCue.Exit, "failed to unnest and return outside");
        Check(sounds.Count == k, "construction sounds repeated");
        outing.Start(Activity.ClearHouse, inside, Work, 1, reduced, pet: pet);
        Check(!outing.Active && outing.Progress == 0, "clear did not pack house");

        void Expect(SoundCue expected, float at)
        {
            Check(k < sounds.Count && sounds[k].Cue == expected, $"missing {expected} for {pet}");
            float delay = sounds[k++].Time - began - at * cycle;
            Check(delay >= -.002f && delay <= dt + .002f, $"mistimed {expected} for {pet}");
        }
    }

    static void Doorway(Species pet)
    {
        const float dt = 1f / 120;
        float scale = (int)pet % 2 == 0 ? .56f : 1.6f;
        var outing = new Outing();
        var cues = new List<SoundCue>();
        outing.Sound += s => { if (s is SoundCue.Enter or SoundCue.Exit) cues.Add(s); };
        outing.Start(Activity.Home, Start, Work, scale, false, pet: pet);
        Check(!outing.LeaveHome(), "exited while still building");
        for (int i = 0; i < 180 && outing.Progress < 1; ++i) outing.Step(.25f);
        float previous = 0;
        bool partial = false, peeked = false;
        for (int i = 0; i < 12 * 120; ++i)
        {
            var before = outing.Ground;
            var frame = outing.Step(dt);
            float depth = outing.Inside;
            if (depth > 0)
            {
                Check(depth >= previous && depth <= 1 && depth - previous < .08f &&
                    Math.Abs(frame.Origin.X - outing.Door.X) <= 34.01f * scale &&
                    Vector2.Distance(before, frame.Origin) < 2 * scale, "entry skipped the lip");
                partial |= depth < 1;
                peeked |= depth == 1 && Math.Abs(frame.Pose.Gaze) > .4f;
            }
            previous = depth;
            if (frame.Pose.Action == Act.Sleep) break;
        }
        Vector2 bed = outing.Door - Vector2.UnitY * (Outing.BedHeight(pet) * scale);
        Check(outing.Inside == 1 && outing.Ground == bed && partial && peeked &&
            cues.SequenceEqual([SoundCue.Enter]), $"missing turn or sleep inside {pet} home");

        // Turn around halfway through the doorway. LeaveHome must use the
        // displayed position, including the current hop height and depth.
        outing.Stop();
        outing.Start(Activity.Home, Start, Work, scale, false, pet: pet);
        for (int i = 0; i < 30 * 120 && outing.Inside < .4f; ++i) outing.Step(dt);
        Vector2 point = outing.Ground;
        float depthAtTurn = outing.Inside;
        Check(depthAtTurn is > .35f and < .5f && outing.LeaveHome(), "cannot interrupt an entry");
        var turning = outing.Step(0);
        Check(turning.Origin == point && outing.Inside == depthAtTurn, "abrupt mid-entry reversal");
        for (int i = 0; i < 2 * 120 && outing.Active; ++i)
        {
            float angle = turning.Pose.Heading;
            turning = outing.Step(dt);
            Check(Math.Abs(angle - turning.Pose.Heading) <= 12.01f * dt, "snapped around in the doorway");
        }
        Check(!outing.Active && outing.Inside == 0 &&
            cues.SequenceEqual([SoundCue.Enter, SoundCue.Enter, SoundCue.Exit]), "unbalanced doorway cues");

        outing.Start(Activity.Home, Start, Work, scale, false, pet: pet);
        var nod = Until(outing, Act.Sit, dt);
        for (int i = 0; i < 3 * 120 && nod.Pose.Doze < .4f; ++i) nod = outing.Step(dt);
        Check(nod.Pose.Action == Act.Sit && nod.Pose.Doze is > 0 and < 1 && outing.LeaveHome(),
            "could not leave during a nod");
        Check(outing.Step(0) == nod, "interrupted nod changed the departure pose");
        for (int i = 0; i < 24; ++i)
        {
            var next = outing.Step(dt);
            if (next.Pose.Action != Act.Sit) break;
            Check(next.Pose.Seated <= nod.Pose.Seated && next.Pose.Doze <= nod.Pose.Doze &&
                next.Pose.Blink <= nod.Pose.Blink, "sat back down while leaving");
            nod = next;
        }
        Check(nod.Pose.Seated < .01f, "stood up abruptly before leaving");
    }

    static void InterruptAndPack()
    {
        var outing = new Outing();
        outing.Start(Activity.Build, Start, Work, 1, false);
        Check(outing.Step(float.NaN).Origin == Start && outing.Step(-1).Origin == Start, "invalid time advanced travel");
        Until(outing, Act.Both);
        Check(outing.Progress is > 0 and < 1, "no partial build");
        outing.Stop();
        Check(!outing.Active && outing.Progress == 0, "abandoned build left a partial house");
        outing.Start(Activity.Build, Start, Work, 1, false);
        Until(outing, Act.Wave);
        outing.Stop(pack: true);
        Check(!outing.Active && outing.Progress == 0, "explicit pack kept completed house");
        try { outing.Step(Tick); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Outing: stepped a stopped activity");
    }

    static void DisplayChanges()
    {
        var outing = new Outing();
        outing.Start(Activity.Build, Start, Work, 1, false);
        Until(outing, Act.Wave);
        Vector2 original = outing.Door;
        outing.Start(Activity.Home, Start, Work, 1.5f, false);
        Check(outing.Current == Activity.Build && outing.Progress == 0 &&
            outing.Door.X - Work.Left == (original.X - Work.Left) * 1.5f, "reused stale size after DPI change");
        Until(outing, Act.Wave);
        Rectangle other = new(0, 0, 1440, 920);
        outing.Start(Activity.Home, new(1070, 360), other, 1.5f, false);
        Check(outing.Current == Activity.Build && outing.Progress == 0 &&
            other.Contains((int)outing.Door.X, (int)outing.Door.Y), "left house on previous display");
    }
}
