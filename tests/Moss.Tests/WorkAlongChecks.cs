using Moss.Core;
using Moss.Windows;
using System.Numerics;

internal static class WorkAlongChecks
{
    static readonly Rectangle Screen = new(-1920, -200, 1920, 1040);
    static readonly WorkSurface Surface = new(new(-1660, -40, 1220, 780), Screen, 1.25f);
    static readonly EditFocus Editor = new(42, new(-1600, 0, 1000, 710), new(-529, 679, 2, 16), 17, 1, true);
    static readonly PointerSample Mouse = new(new(-1000, 340));

    public static void Run()
    {
        ContactTiming();
        ChatBox();
        foreach (int fps in new[] { 30, 60, 144, 240 })
        {
            TypingBurst(fps);
            var desk = new WorkAlong();
            var options = new Preferences { Pet = Species.Bean, Size = 64 };
            var focus = Editor;
            var surface = Surface;
            FollowerFrame pet = new(new(-850, 130), new Pose(), 0);
            var pointer = Mouse;
            float dt = 1f / fps;
            double now = 0;
            bool Tick()
            {
                now += dt;
                if (!desk.TryStep(focus, surface, pointer, options, pet, now, dt, out var next)) return false;
                Check(next.Contact == 0 && next.Pose.Action is Act.Walk or Act.Run or Act.Bound or Act.Sit,
                    "Work mode stole an interaction");
                Check(desk.Frame.Open is >= 0 and <= 1 && desk.Frame.LeftTap is >= 0 and <= 1 &&
                    desk.Frame.RightTap is >= 0 and <= 1, "Gesture left its bounds");
                pet = next;
                return true;
            }

            Check(!Tick(), "A single edit started work mode");
            for (int i = 0; i < fps / 2; ++i) Check(!Tick(), "One pulse was consumed twice");
            focus = focus with { Epoch = 18, Serial = 2 };
            Check(!Tick(), "Changes from different fields were joined");
            focus = focus with { Serial = 3 };
            Check(Tick() && desk.Active && desk.Frame.Open == 0, "Two verified edits did not start travel");
            var prior = pet.Origin;
            float opened = 0;
            // A moving caret crosses the proposed seat twice while the pet
            // is on its way. Don’t reapply old progress to the new route.
            for (int i = 0; i < 2 * fps; i++)
            {
                if (i == fps / 3) focus = focus with { Caret = new(-1602, 697, 2, 17) };
                if (i == fps / 2) focus = focus with { Caret = Editor.Caret };
                Check(Tick(), "Approach interrupted");
                Check(Vector2.Distance(prior, pet.Origin) < 2400 * dt, "Jumped across the desktop");
                Check(desk.Frame.Open >= opened, "Reversed the unfolding keyboard");
                opened = desk.Frame.Open;
                prior = pet.Origin;
            }
            Check(opened == 1 && pet.Pose.Action == Act.Sit && pet.Origin.X < -1350 && pet.Origin.Y is > 650 and < 722,
                "Did not settle near the bottom away from the caret");
            Check(desk.Frame.LeftTap == 0 && desk.Frame.RightTap == 0, "Kept typing without fresh changes");
            for (int i = 0; i < 2; i++)
            {
                focus = focus with { Serial = focus.Serial + 1 };
                float peak = 0;
                for (int j = 0; j < fps / 4; j++)
                {
                    Check(Tick(), "Desk closed during a tap");
                    peak = Math.Max(peak, i == 0 ? desk.Frame.LeftTap : desk.Frame.RightTap);
                }
                Check(peak > .75f && pet.Origin == prior, "No distinct planted tap");
            }
            focus = focus with { Recent = false };
            pointer = pointer with { Position = pointer.Position + new Vector2(26, 0), Pressed = Buttons.Left };
            Check(Tick() && desk.Frame.Click > 0 && desk.Frame.Mouse > 0, "Mouse did not respond");
            pointer = Mouse;
            focus = default;
            Check(Tick() && desk.Frame is { Open: > 0 and < 1, LeftTap: 0, RightTap: 0, Click: 0 },
                "A lost field did not immediately stop taps and fold the desk");
            for (int i = 0; i < fps / 2; i++) Check(!Tick() || pet.Origin == prior, "Moved before packing up");
            Check(!desk.Active && desk.Frame == default, "Keyboard remained after exit");

            focus = Editor;
            options = options with { ReducedMotion = true };
            Check(!Tick(), "Reset retained edit history");
            focus = focus with { Serial = 2 };
            Check(Tick() && desk.Frame == new WorkFrame(1) && pet.Pose.ReducedMotion, "Reduced motion ignored");
            var seat = pet.Origin;
            options = options with { ReducedMotion = false };
            Check(Tick() && pet.Origin == seat && desk.Frame == new WorkFrame(1),
                "Returning from reduced motion replayed the trip to the desk");
            for (int i = 0; i < fps * 5; i++) Tick();
            Check(!desk.Active, "A stale pulse held the desk open indefinitely");
            desk.Reset();
            options = options with { WorkAlong = false };
            for (int i = 0; i < 10; i++)
            {
                focus = focus with { Serial = focus.Serial + 1 };
                Check(!Tick(), "Disabled work mode started");
            }
            options = options with { WorkAlong = true };
            surface = new(new(50, 50, 20, 20), Screen, 1);
            for (int i = 0; i < 4; i++)
            {
                focus = focus with { Serial = focus.Serial + 1 };
                Check(!Tick(), "Moved to an inaccessible client area");
            }
        }
    }

    static void TypingBurst(int fps)
    {
        var desk = new WorkAlong();
        var activity = new EditActivity();
        var window = new EditWindow(42, 43, 44);
        var field = new Rectangle(-1650, 610, 1200, 120);
        var options = new Preferences { Size = 64 };
        FollowerFrame pet = new(Mouse.Position, new Pose(), 0);
        // Model a provider posting edits 35 ms after the corresponding
        // input. Discovery misses the first one. Later reports land on a
        // 40 ms cadence independent of the monitor's refresh frequency.
        const int start = 10000;
        int last = start;
        bool left = false, right = false;
        for (int frame = 0; frame <= 3 * fps; frame++)
        {
            int elapsed = frame * 1000 / fps, now = start + elapsed;
            int latest = start + elapsed / 100 * 100;
            bool pulse = DesktopInput.Fresh((uint)last, (uint)latest, now);
            last = latest;
            int sample = elapsed / 40 * 40;
            int change = sample >= 135 ? start + (sample - 35) / 100 * 100 + 35 : 0;
            EditReport report = sample < 80 ? default : new(1, field, change);
            var focus = activity.Update(now, pulse, false, window, default, report, start + sample);
            if (desk.TryStep(focus, Surface, Mouse, options, pet, elapsed / 1000d, 1f / fps, out var next))
                pet = next;
            if (elapsed < 235) Check(!desk.Active, "Started before two distinct edits");
            if (elapsed >= 350) Check(desk.Active, $"Lost the typing burst at {fps} Hz");
            left |= desk.Frame.LeftTap > .75f;
            right |= desk.Frame.RightTap > .75f;
        }
        Check(left && right && pet.Origin.Y < field.Top, $"Missing typing response at {fps} Hz");
        var lost = activity.Update(start + 3010, true, false, window, default, default, start + 3010);
        desk.TryStep(lost, Surface, Mouse, options, pet, 3.01, 1f / fps, out _);
        Check(desk.Frame is { Open: < 1, LeftTap: 0, RightTap: 0 }, "Kept typing after losing verification");
    }

    static void ChatBox()
    {
        // Browser chat fields frequently have no Win32 caret and span both
        // lower corners. The desk still fits just above the composer.
        var field = Editor with { Caret = Rectangle.Empty, Bounds = new(-1650, 610, 1200, 120) };
        var seat = Surface.Seat(field, Mouse.Position, 1, null);
        Check(seat is Vector2 spot && spot.Y + 29 < field.Bounds.Top &&
            spot.Y - 129 >= Surface.Client.Top && spot.X == Surface.Client.Left + 82,
            "No safe seat above a full-width chat box");
        Check(Surface.Seat(field, new(-1640, 720), 1, seat) == seat, "Chased the mouse over a chat box");
        var cramped = Surface with { Client = new(-1660, 510, 1220, 230) };
        Check(cramped.Seat(field with { Bounds = new(-1650, 630, 1200, 100) }, Mouse.Position, 1, null) == null,
            "The keyboard covered the input or escaped the window");
    }

    static void ContactTiming()
    {
        var taps = new WorkTaps();
        taps.Press(new(true, 16), 10);
        Check(taps.Frame(10) is { LeftCap: 16, LeftTap: > 0, RightCap: 0 }, "Delayed key response");
        taps.Press(new(false, 7), 10.04);
        Check(taps.Frame(10.08) is { LeftCap: 16, RightCap: 7, LeftTap: > .5f, RightTap: > .8f },
            "The second paw cut off the first");
        taps.Press(new(true, 4), 10.10);
        Check(taps.Frame(10.15) is { LeftCap: 4, RightCap: 7, LeftTap: > .95f },
            "A same-hand strike queued the old contact");
        Check(taps.Frame(10.22) is { LeftCap: 4, RightCap: 0, RightTap: 0 }, "Expired contact remained");
        Check(taps.Frame(11) == new WorkFrame(1), "A stalled frame preserved a key");
        taps.Press(new(true, WorkKey.Space), 12);
        Check(taps.Frame(12.05) is { LeftCap: 25, RightCap: 25, LeftTap: > .95f, RightTap: > .95f },
            "Split space bar did not move together");
        taps.Reset();
        Check(taps.Frame(12.08) == new WorkFrame(1), "Focus reset leaked a contact");
        taps.Press(new(true, 26), 12.1);
        taps.Press(new(false, -1), 12.1);
        Check(taps.Frame(12.15) == new WorkFrame(1), "An unknown cap moved a paw");
    }

    static void Check(bool passed, string failure)
    {
        if (!passed) throw new InvalidOperationException(failure);
    }
}
