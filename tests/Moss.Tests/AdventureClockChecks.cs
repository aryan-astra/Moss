using System.Numerics;
using Moss.Core;

public static class AdventureClockChecks
{
    public static void Run()
    {
        var clock = new AdventureClock(71);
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

        (int Delay, Activity Choice) Wait(AdventureClock timer, Preferences options, bool home)
        {
            for (int second = 1; second <= 58; ++second)
            {
                if (timer.Next(cursor, 1, 1, false, options, home) is not Activity choice) continue;
                Check(second >= 32, "Started too early");
                return (second, choice);
            }
            throw new Exception("Never started an adventure");
        }

        foreach (Species pet in Enum.GetValues<Species>())
        {
            var slow = new AdventureClock(240 + (int)pet);
            var fast = new AdventureClock(240 + (int)pet);
            var delays = new HashSet<int>();
            var choices = new List<Activity>();
            for (int i = 0; i < 160; ++i)
            {
                bool home = i % 2 == 0;
                var next = Wait(slow, prefs with { Pet = pet, Tempo = 50 }, home);
                Check(next == Wait(fast, prefs with { Pet = pet, Tempo = 150 }, home), "Seed or tempo drift");
                Check(next.Choice != (home ? Activity.Build : Activity.Home), "Ignored cottage state");
                delays.Add(next.Delay);
                choices.Add(next.Choice);
            }
            Check(delays.Count > 10, "Fixed idle timer");
            foreach (var goal in new[] { Personality.For(pet).Favorite, Activity.Yarn, Activity.Football,
                         Activity.Perch, Activity.Roam, Activity.Build, Activity.Home })
                Check(choices.Contains(goal), $"{pet} never selected {goal}");
        }

        // Give guest and resident the same random draws. Only the favorite
        // should differ when a new pause selects the pet's own game.
        var bengal = new Preferences { Pet = Species.Cat, Guest = true, Breed = "bengal" };
        bool pickedFavorite = false;
        for (int seed = 0; seed < 32; seed++)
        {
            var guest = Wait(new AdventureClock(seed), bengal, false);
            var tabby = Wait(new AdventureClock(seed), new Preferences(), false);
            Check(guest.Delay == tabby.Delay, "guest changed the quiet interval");
            if (guest.Choice == tabby.Choice) continue;
            Check(guest.Choice == Activity.Butterfly && tabby.Choice == Activity.Yarn, "wrong guest game");
            pickedFavorite = true;
        }
        Check(pickedFavorite, "guest never selected its favorite");
        Check(clock.Next(cursor, 31, 1, false, prefs, false) == null, "Premature exploration");
        Check(clock.Next(drag, 1, 1, false, prefs, false) == null, "Ignored new drag");
        Check(clock.Next(cursor, 31, 1, false, prefs, false) == null, "Stale inactivity");
        clock.Begin(cursor.Position, Activity.Yarn, true);
        Check(!clock.Interrupted(cursor, 1, 1, false, false), "Stopped while idle");
        var motion = cursor with { Position = cursor.Position + new Vector2(10, 0) };
        Check(clock.Interrupted(motion, 1, 1, false, false), "Ignored a returning user");
        clock.Reset();
        clock.Begin(cursor.Position, Activity.Build, true);
        Check(clock.Interrupted(cursor, 1, 1, false, true), "Ignored typing during an auto build");
        clock.Reset();
        clock.Begin(cursor.Position, Activity.ClearHouse, false);
        for (int i = 0; i < 80; i++)
            Check(Wait(clock, prefs, false).Choice is not (Activity.Home or Activity.Build), "Rebuilt after packing");

        var click = cursor with { Pressed = Buttons.Left };
        clock.Begin(cursor.Position, Activity.Roam, false);
        Check(!clock.Interrupted(click, 1, .1f, false, false), "Cancelled on launch click");
        Check(clock.Interrupted(click, 1, .3f, false, false), "Failed to release to pointer");
        clock.Begin(cursor.Position, Activity.Home, false);
        Check(!clock.Interrupted(motion, 1, 2, true, false), "Interrupted settling");
        Check(clock.Interrupted(cursor with { Position = Vector2.Zero }, 1, .2f, true, false), "Stayed parked");
        // Mirror the order used on the desktop during an automatic nap.
        // Four pixels reset the quiet timer, but two such moves must still
        // add up to a five-pixel interruption in the other direction.
        var perch = new Vector2(500, 0);
        bool Rest(float x)
        {
            var input = new PointerSample(new(x, 0));
            if (clock.Interrupted(input, 1, .04f, true, false, perch)) return false;
            clock.Next(input, .04f, 1, false, prefs, true);
            return true;
        }
        clock.Begin(Vector2.Zero, Activity.Home, true);
        Check(Rest(-4) && !Rest(-8), "Slow retreat kept moving the resting position");
        clock.Begin(Vector2.Zero, Activity.Perch, true);
        for (int i = 1; i <= 20; i++) Check(Rest(i * 8), "An approaching hand ended the visit");
        Check(Rest(160), "Lost approach grace between frames");
        bool ended = false;
        for (int i = 0; i < 10 && !ended; i++) ended = !Rest(160);
        Check(ended, "Stopped halfway to a perch without returning to follow");
        foreach (bool auto in new[] { true, false })
        {
            var pet = new Vector2(560, 360);
            clock.Begin(Vector2.Zero, Activity.Home, auto);
            clock.Interrupted(new(Vector2.Zero), 1, .4f, true, false, pet);
            for (int i = 1; i < 30; ++i)
            {
                var approach = new PointerSample(pet * (i / 30f));
                Check(!clock.Interrupted(approach, 1, .02f, true, false, pet), "Left before a pat");
                Check(!clock.Interrupted(approach, 1, .03f, true, false, pet), "Lost a slow approach");
            }
            Check(clock.Interrupted(new(pet * .63f), 1, .04f, true, false, pet), "Ignored retreat");
        }
    }

    static void Check(bool condition, string detail)
    {
        if (!condition) throw new Exception(detail);
    }
}
