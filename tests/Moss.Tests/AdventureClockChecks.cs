using System.Numerics;
using Moss.Core;

public static class AdventureClockChecks
{
    public static void Run()
    {
        var clock = new AdventureClock();
        var cursor = new PointerSample(new(-1111, -12));
        var prefs = new Preferences { Pet = Species.BlackCat };
        var drag = cursor with { Held = Buttons.Left };
        for (int i = 0; i < 150; ++i)
        {
            Check(clock.Next(drag, 1, 1, false, prefs, false) == null, "Interrupted a drag");
            Check(clock.Next(cursor, 1, 1, true, prefs, false) == null, "Interrupted typing");
            Check(clock.Next(cursor, 1, 1, false, prefs with { Explore = false }, false) == null, "Disabled");
            Check(clock.Next(cursor, 1, 1, false, prefs with { ReducedMotion = true }, false) == null, "Reduced");
        }

        Activity? Wait(bool home, int tempo)
        {
            for (int i = 0; i < 41; ++i)
                Check(clock.Next(cursor, 1, 1, false, prefs with { Tempo = tempo }, home) == null, "Started too early");
            return clock.Next(cursor, 1, 1, false, prefs with { Tempo = tempo }, home);
        }

        Check(Wait(false, 50) == Activity.Yarn, "Soot lost the yarn");
        clock.Begin(cursor.Position, Activity.Yarn, true);
        Check(!clock.Interrupted(cursor, 1, 1, false, false), "Stopped while idle");
        var motion = cursor with { Position = cursor.Position + new Vector2(10, 0) };
        Check(clock.Interrupted(motion, 1, 1, false, false), "Ignored a returning user");
        clock.Reset();
        Check(Wait(false, 150) == Activity.Build, "Build a first house");
        clock.Begin(cursor.Position, Activity.Build, true);
        Check(clock.Interrupted(cursor, 1, 1, false, true), "Ignored typing during an auto build");
        clock.Reset();
        Check(Wait(true, 80) == Activity.Perch && Wait(true, 80) == Activity.Roam, "Explore the screen");
        Check(Wait(true, 80) == Activity.Yarn && Wait(true, 80) == Activity.Home, "Return to cottage");
        clock.Begin(cursor.Position, Activity.ClearHouse, false);
        for (int i = 0; i < 8; i++) Check(Wait(false, 80) is not (Activity.Home or Activity.Build), "Rebuilt after packing");

        var click = cursor with { Pressed = Buttons.Left };
        clock.Begin(cursor.Position, Activity.Roam, false);
        Check(!clock.Interrupted(click, 1, .1f, false, false), "Cancelled on launch click");
        Check(clock.Interrupted(click, 1, .3f, false, false), "Failed to release to pointer");
        clock.Begin(cursor.Position, Activity.Home, false);
        Check(!clock.Interrupted(motion, 1, 2, true, false), "Interrupted settling");
        Check(clock.Interrupted(cursor with { Position = Vector2.Zero }, 1, .2f, true, false), "Stayed parked");
    }

    static void Check(bool condition, string detail)
    {
        if (!condition) throw new Exception(detail);
    }
}
