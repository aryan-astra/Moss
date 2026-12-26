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
        Tour(false);
        Tour(true);
        BuildAndReturn(1f / 120, false, Start);
        BuildAndReturn(.25f, true, new(-150, -310));
        InterruptAndPack();
        DisplayChanges();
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
        }
        Vector2 ledge = new(-1040, -375);
        outing.Start(Activity.Perch, Start, Work, scale, false, ledge);
        Check(Until(outing, Act.Sniff).Origin == ledge && outing.Resting, "missed window ledge");
        outing.Start(Activity.Perch, Start, Work, scale, false);
        var fallback = Until(outing, Act.Sniff).Origin;
        Check(fallback.X == Work.Left + Work.Width * .5f &&
            fallback.Y == Excursion.Corner(Work, scale, Activity.TopLeft).Y, "missed top-center fallback");
        CheckRest(outing, fallback);
    }

    static void CheckRest(Outing outing, Vector2 point)
    {
        foreach (var action in new[] { Act.Sit, Act.Lie, Act.Sleep })
            Check(Until(outing, action).Origin == point && outing.Resting, $"moved during {action}");
        float previous = 0;
        for (int i = 0; i * Tick < Duration(Act.Sleep) * 3; i++)
        {
            var frame = outing.Step(Tick);
            Check(frame.Origin == point && frame.Pose.Action == Act.Sleep && frame.Pose.Gaze == 0 &&
                frame.Pose.Progress >= previous && frame.Pose.Blink == 1, "sleeping pet unfolded or woke");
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

    static void BuildAndReturn(float dt, bool reduced, Vector2 from)
    {
        var outing = new Outing();
        List<(SoundCue Cue, float Progress)> sounds = [];
        outing.Sound += cue => sounds.Add((cue, outing.Progress));
        outing.Start(Activity.Home, from, Work, 1, reduced);
        Check(outing.Current == Activity.Build && outing.Progress == 0, "missing house did not start construction");
        var first = Until(outing, Act.Build, dt);
        Vector2 door = outing.Door;
        float side = Math.Sign(door.X - first.Origin.X);
        Check(side == (from.X < -800 ? -1 : 1) && first.Pose.Direction == side &&
            first.Origin.Y == door.Y && sounds.Count == 0, "builder faced away or knocked during travel");
        float cycle = Duration(Act.Build);
        float total = 4 * cycle;
        float age = first.Pose.Time;
        while (outing.Progress < 1 && age < total + .5f)
        {
            float before = outing.Progress;
            var frame = outing.Step(dt);
            age += dt;
            Check(outing.Progress >= before && Math.Abs(outing.Progress - Math.Min(1, age / total)) < .0001f,
                "construction drifted from the four work cycles");
            Check(frame.Pose.ReducedMotion == reduced && frame.Origin == first.Origin && !outing.Resting,
                "builder moved or rested before completion");
            Check(frame.Pose.Action == (outing.Progress < 1 ? Act.Build : reduced ? Act.Sit : Act.Wave),
                "incorrect completion gesture");
        }
        Check(sounds.Count == 9 && sounds[^1] == (SoundCue.Complete, 1f), "expected eight knocks and completion");
        float[] strokes = [.35f, .8f, 1.35f, 1.8f, 2.35f, 2.8f, 3.35f, 3.8f];
        for (int i = 0; i < strokes.Length; i++)
        {
            float delay = sounds[i].Progress * total - strokes[i] * cycle;
            Check(sounds[i].Cue == SoundCue.Wood && delay >= -.0001f && delay <= dt + .0001f,
                "knock did not coincide with paw contact");
        }

        while (outing.Current == Activity.Build && age < total + 6) { outing.Step(dt); age += dt; }
        Check(outing.Current == Activity.Home && outing.Progress == 1, "builder never went home");
        Vector2 inside = door - new Vector2(0, 6);
        CheckRest(outing, inside);
        outing.Stop();
        Check(!outing.Active && !outing.Resting && outing.Progress == 1, "ordinary stop packed a finished house");
        outing.Start(Activity.Home, Start, Work, 1, reduced);
        Check(outing.Current == Activity.Home && outing.Door == door, "returning rebuilt the house");
        CheckRest(outing, inside);
        Check(sounds.Count == 9, "construction sounds repeated");
        outing.Start(Activity.ClearHouse, inside, Work, 1, reduced);
        Check(!outing.Active && outing.Progress == 0, "clear did not pack house");
    }

    static void InterruptAndPack()
    {
        var outing = new Outing();
        outing.Start(Activity.Build, Start, Work, 1, false);
        Check(outing.Step(float.NaN).Origin == Start && outing.Step(-1).Origin == Start, "invalid time advanced travel");
        Until(outing, Act.Build);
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
