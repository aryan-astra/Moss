using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

// Exercise real Windows capture on an offscreen monitor with an in-memory
// switch. The normal test suite must never change the user's display.
internal static class NightLampChecks
{
    public static void Run()
    {
        foreach (var scale in new[] { 1f, 1.5f, 2f })
        {
            bool lit = false;
            int reads = 0, writes = 0;
            Exercise(scale, toggle =>
            {
                if (toggle)
                {
                    writes++;
                    lit = !lit;
                }
                else reads++;
                return Task.FromResult<bool?>(lit);
            });
            Check(!lit && writes == 2, "Expected exactly two switch requests");
            Check(reads >= 3, "The lamp missed a status refresh");
        }
        CheckFirstPull();
        CheckConfirmation();
        CheckSlowSwitch();
        CheckUnavailable();
    }

    internal static void Exercise(float scale, Func<bool, Task<bool?>> request)
    {
        var desktop = SystemInformation.VirtualScreen;
        var area = new Rectangle(desktop.Left - 2200, desktop.Top - 1450, 1920, 1080);
        double now = 0;
        using var lamp = new NightLamp(request, () => now);
        int switches = 0;
        lamp.Switched += () => switches++;
        var sounds = new List<float>();
        int rewinds = 0, slides = 0, latches = 0;
        lamp.Sound += (cue, speed) =>
        {
            if (cue != SoundCue.Latch) Check(speed > 0 && float.IsFinite(speed), "Invalid travel speed");
            switch (cue)
            {
                case SoundCue.Chain: sounds.Add(speed); break;
                case SoundCue.Rail: slides++; break;
                case SoundCue.Rewind: rewinds++; break;
                case SoundCue.Latch: latches++; break;
                default: throw new Exception($"Unexpected lamp sound {cue}");
            }
        };
        var target = lamp.Globe;
        Point Center()
        {
            var box = target.Bounds;
            return new(box.Left + box.Width / 2, box.Top + box.Height / 2);
        }
        PointerSample Frame(Point p, Buttons held = Buttons.None, bool show = true) =>
            lamp.Update(new(new Vector2(p.X, p.Y), held, held), area, scale, show, false, now += 1d / 120, 1f / 120);
        void Send(int msg, Point p) => SendMessageW(target.Handle, msg, 0,
            (p.X - target.Bounds.Left & 65535) | ((p.Y - target.Bounds.Top) << 16));
        void WaitFor(bool expected)
        {
            long limit = Environment.TickCount64 + 6500;
            while (lamp.Lit != expected && Environment.TickCount64 < limit)
            {
                Frame(area.Location);
                Thread.Sleep(5);
            }
            Check(lamp.Lit == expected, "Lamp never confirmed state " + expected);
        }
        void Rest()
        {
            for (int i = 0; i < 600 && lamp.Active; i++) Frame(area.Location);
            Check(!lamp.Active, "Lamp continued rendering at rest");
        }
        void ReleaseAt(Point end)
        {
            Send(0x201, Center());
            Check(target.Held, "Could not grab the bulb to move it");
            Frame(end, Buttons.Left);
            Send(0x202, end);
            Frame(end);
            Rest();
        }
        bool Hanging() => !lamp.Docked && Center() == new Point(
            lamp.Mount.Bounds.Left + lamp.Mount.Bounds.Width / 2,
            area.Top + (int)MathF.Round(PullCord.RestLength * scale));
        void Stretch(bool lit)
        {
            int before = sounds.Count;
            Point start = Center();
            var end = new Point(start.X, area.Bottom - 24);
            Send(0x201, start);
            for (int i = 1; i <= 180; ++i)
            {
                var y = start.Y + (int)((end.Y - start.Y) * (.5 - .5 * Math.Cos(Math.PI * i / 180)));
                Frame(new(start.X, y), Buttons.Left);
            }
            Send(0x202, end);
            int pulled = sounds.Count;
            int previous = rewinds;
            Check(pulled > before + 8 && sounds.All(s => s > 0 && float.IsFinite(s)),
                "No chain sound during a long pull");
            Frame(end);
            Rest();
            Check(sounds.Count == pulled && rewinds > previous, "Expected winding rather than payout on return");
            int settled = rewinds;
            for (int i = 0; i < 16; i++) Frame(end);
            Check(rewinds == settled, "Motor kept running after the reel stopped");
            Check(lamp.Lit == lit && Hanging(), "Slow full-height pull switched or parked the bulb");
        }
        void Slide()
        {
            var grip = lamp.Mount;
            int saved = 0;
            lamp.PositionChanged += _ => saved++;
            int x = grip.Bounds.Left + grip.Bounds.Width / 2;
            int y = area.Top + grip.Bounds.Height / 2;
            int offset = Center().X - x;
            Check(grip.Bounds.Top == area.Top && x - area.Left <= 28 * scale && offset > 0, "Initial left rail");
            void Mouse(int msg, int sx, int sy) => SendMessageW(grip.Handle, msg, 0,
                (sx - grip.Bounds.Left & 65535) | ((sy - grip.Bounds.Top) << 16));
            Mouse(0x201, x, y);
            Check(grip.Held && !lamp.HoldingBulb, "Rail slide also grabbed the globe");
            var input = Frame(new(area.Right + 100, area.Bottom + 100), Buttons.Left);
            int right = grip.Bounds.Left + grip.Bounds.Width / 2;
            Check(grip.Bounds.Top == area.Top && right > area.Right - 82 * scale &&
                Center().X == right + offset && area.Contains(target.Bounds) && saved == 0 &&
                input.Held == 0 && lamp.Active, "Grip did not carry the magnet along the top");
            Mouse(0x202, area.Right + 100, area.Bottom + 100);
            Frame(area.Location);
            Check(!grip.Held && saved == 1 && lamp.Position == 1 && lamp.Lit == false, "Slide did not persist");
            Mouse(0x201, right, y);
            Frame(new(area.Left - 100, area.Top - 10), Buttons.Left);
            Mouse(0x01f, x, y);
            Frame(area.Location);
            Check(Center().X == right + offset && saved == 1 && !grip.Held, "Cancelled slide persisted");
            Mouse(0x201, right, y);
            Frame(new(area.Left - 100, area.Top - 100), Buttons.Left);
            Frame(new(area.Left - 100, area.Top - 100));
            Check(saved == 2 && lamp.Position == 0 && Center().X == x + offset && !grip.Held &&
                !lamp.Active && lamp.Docked && switches == 0, "Left stop or missed button-up failed");
        }
        void Pull()
        {
            Point start = Center();
            int before = sounds.Count;
            bool parked = lamp.Docked;
            Send(0x201, start);
            Check(target.Held && lamp.HoldingBulb, "Native bulb handle did not acquire capture");
            // A short tug from the keeper loads the spring even before the
            // chain reaches its normal hanging length.
            int ticks = parked ? 5 : 8;
            Point flick = new(start.X, start.Y + (int)((parked ? 45 : 82) * scale));
            for (int i = 1; i <= 18; ++i)
                Frame(new(start.X, start.Y + (flick.Y - start.Y) * Math.Min(i, ticks) / ticks), Buttons.Left);
            Check(sounds.Count > before, "The reel was silent during a short downward tug");
            Point bottom = new(area.Right - 30, area.Bottom - 43);
            for (int j = 1; j <= 16; j++)
            {
                Point p = new(flick.X + (bottom.X - flick.X) * j / 16, flick.Y + (bottom.Y - flick.Y) * j / 16);
                var result = Frame(p, Buttons.Left);
                Check(result.Pressed == 0 && result.Held == 0, "Bulb press also reached the pet");
            }
            Check(target.HitTest(bottom), "Globe failed to follow a diagonal pull");
            Send(0x202, bottom);
            Check(!target.Held && !lamp.HoldingBulb, "Release kept capture");
            Frame(bottom);
        }

        Frame(area.Location);
        WaitFor(false);
        var dock = Center();
        Check(lamp.Docked && target.HitTest(dock), "Unparked default");
        Check(lamp.Light == default, "Unlit lamp emitted light");
        Slide();
        Check(sounds.Count == 0 && slides > 0 && rewinds == 0 && latches == 0,
            "Moving the rail should play only the carriage sound");
        Check(!target.HitTest(new(dock.X - (int)(56 * scale), dock.Y)), "Cord blocked the desktop");
        var ordinary = Frame(area.Location, Buttons.Left);
        Check(ordinary.Pressed == Buttons.Left && ordinary.Held == Buttons.Left, "Ordinary clicks intercepted");
        Send(0x201, dock);
        Frame(new(dock.X + (int)(14 * scale), dock.Y), Buttons.Left);
        Frame(dock, Buttons.Left);
        Frame(new(dock.X, dock.Y + (int)(23 * scale)), Buttons.Left);
        Frame(new(dock.X, dock.Y + 10), Buttons.Left);
        Check(sounds.Count == 0, "A wobble at the keeper or lifting slack rattled the reel");
        Send(0x01f, dock); // WM_CANCELMODE
        for (int i = 0; i < 5; ++i)
        {
            var hold = lamp.Update(new(new Vector2(dock.X, dock.Y), Buttons.Left | Buttons.Right),
                area, scale, true, false, now += 1d / 120, 1f / 120);
            Check(hold.Held == Buttons.Right && !lamp.HoldingBulb, "Cancelled grip leaked to the pet");
        }
        Frame(area.Location);
        Check(!target.Held && lamp.Docked && !lamp.Lit!.Value, "Cancellation triggered a pull");

        Send(0x201, dock);
        now += .30;
        Point resume = new(dock.X, dock.Y + (int)(150 * scale));
        Frame(resume, Buttons.Left);
        Send(0x202, resume);
        Frame(resume);
        Rest();
        Check(lamp.Lit == false && switches == 0 && Hanging(), "Delayed input switched or parked the bulb");

        // A push up into the outlet folds the last links into the mount.
        // A small pull frees the bulb without tripping the light switch.
        ReleaseAt(new(Center().X, dock.Y));
        Check(lamp.Tucked && !lamp.Docked && Center().Y == area.Top + (int)MathF.Round(PullCord.Stow.Y * scale)
            && target.Bounds.Top >= lamp.Mount.Bounds.Bottom, "The recessed globe covered the rail");
        ReleaseAt(Center());
        Check(lamp.Tucked && switches == 0 && latches == 1, "A tap ejected or re-latched the recessed bulb");
        ReleaseAt(new(Center().X, Center().Y + (int)(13 * scale)));
        Check(Hanging() && switches == 0, "A short pull failed to free the recessed bulb");
        var near = new Point(dock.X - (int)(16 * scale), dock.Y);
        var far = new Point(dock.X - (int)(26 * scale), dock.Y);

        // Release outside the radius with enough momentum to pass the
        // keeper just as Windows confirms an off status.
        Send(0x201, Center());
        var left = new Point(dock.X - (int)(52 * scale), dock.Y);
        for (int i = 0; i < 24; ++i) Frame(left, Buttons.Left);
        Frame(far, Buttons.Left);
        Send(0x202, far);
        Frame(far);
        lamp.RefreshStatus();
        Frame(area.Location);
        int dx = Center().X - dock.X, dy = Center().Y - dock.Y;
        Check(dx * dx + dy * dy < 22 * 22 * scale * scale, "The released bulb did not swing past the magnet");
        Frame(area.Location);
        Rest();
        Check(Hanging() && lamp.Lit == false && latches == 1, "A free swing triggered the magnetic catch");

        Stretch(false);
        ReleaseAt(near);
        Check(lamp.Docked && Center() == dock && lamp.Lit == false && switches == 0 && latches == 2,
            "The right magnet missed an unlit bulb");
        Pull();
        WaitFor(true);
        // Moving on to a second display should neither teleport the
        // recovering bulb nor keep it on the old display once settled.
        var neighbour = new Rectangle(area.Left - 1600, area.Top, 1600, 900);
        void OnNeighbour() => lamp.Update(new(new Vector2(neighbour.X + 10, neighbour.Y + 100)),
            neighbour, 1.25f, true, false, now += 1d / 120, 1f / 120);
        OnNeighbour();
        Check(area.Contains(Center()), "A released bulb jumped monitors during its swing");
        for (int i = 0; i < 600 && lamp.Active; i++) OnNeighbour();
        OnNeighbour();
        Check(!lamp.Active && neighbour.Contains(Center()), "A settled bulb did not follow the active display");
        Frame(area.Location);
        Rest();
        Check(Hanging() && switches == 1, "First pull did not leave the bulb hanging");
        Check(lamp.Light.Heat == 1 && lamp.Light.Dpi == scale &&
            Vector2.Distance(lamp.Light.Source, new Vector2(Center().X, Center().Y + 5 * scale)) <= 1,
            "The source did not follow the illuminated diffuser");
        ReleaseAt(near);
        Check(lamp.Docked && Center() == dock && lamp.Lit == true && latches == 3, "Parking a lit bulb changed the switch");
        ReleaseAt(far);
        Check(Hanging() && switches == 1, "Pulling just outside the magnet failed to free the bulb");
        Stretch(true);
        Pull();
        WaitFor(false);
        Rest();
        Check(Hanging() && switches == 2, "Switching off parked a distant bulb");

        Send(0x201, Center());
        Check(target.Held, "Could not grab the hanging bulb before hiding it");
        Frame(Center(), Buttons.Left, false);
        Check(target.Bounds.IsEmpty && !target.Held && lamp.Mount.Bounds.IsEmpty && lamp.Light == default,
            "Hidden light intercepted a press or kept lighting pets");
        lamp.RefreshStatus();
        Frame(area.Location);
        Frame(area.Location);
        Rest();
        Check(Hanging() && target.HitTest(Center()) && lamp.Lit == false && switches == 2,
            "Re-enabling the bulb or refreshing an off status changed the free bulb");
        var foreground = GetForegroundWindow();
        Check(foreground != target.Handle && foreground != lamp.Handle, "Lamp stole focus");
    }

    static void CheckFirstPull()
    {
        var startup = new TaskCompletionSource<bool?>();
        var confirmation = new TaskCompletionSource<bool?>();
        int reads = 0, writes = 0, switches = 0, failures = 0;
        double now = 0;
        Task<bool?> Worker(string command)
        {
            if (command == "status")
            {
                if (++reads == 1) return startup.Task;
                if (reads == 3) return confirmation.Task;
                return Task.FromResult<bool?>(writes == 2);
            }
            Check(command == "on", "First pull reversed a stale startup reading");
            writes++;
            // The first setter echoes success without changing the system.
            return Task.FromResult<bool?>(true);
        }
        Task<bool?>? pending = null;
        using var lamp = new NightLamp(toggle => pending = NightLightBridge.Request(toggle, Worker), () => now);
        lamp.Switched += () => switches++;
        lamp.Unavailable += () => failures++;
        var area = new Rectangle(SystemInformation.VirtualScreen.Left - 1400,
            SystemInformation.VirtualScreen.Top - 1000, 1200, 860);
        void Frame() => lamp.Update(default, area, 1, true, true, now += .02, .02f);
        Frame();
        var bulb = lamp.Globe;
        int x = bulb.Bounds.Width / 2, y = bulb.Bounds.Height / 2;
        SendMessageW(bulb.Handle, 0x201, 0, x | (y << 16));
        now += .02;
        SendMessageW(bulb.Handle, 0x202, 0, x | ((y + 111) << 16));
        Frame();
        Check(reads == 1 && writes == 0, "The first tug raced startup");
        startup.SetResult(true);
        pending!.GetAwaiter().GetResult();
        Frame();
        Frame();
        Check(writes == 1 && switches == 0 && lamp.Lit != true && lamp.Light == default,
            "A stale initial reading or setter acknowledgment lit the bulb");
        confirmation.SetResult(false);
        pending!.GetAwaiter().GetResult();
        for (int i = 0; i < 10; i++) Frame();
        Check(writes == 2 && switches == 1 && failures == 0 && lamp.Lit == true && lamp.Light.Heat == 1,
            "A missed first write required another tug or emitted more than one switch cue");
    }

    static void CheckConfirmation()
    {
        static void Verify(bool? expected, params (string Command, bool? Reply)[] script)
        {
            int step = 0;
            Task<bool?> Worker(string command)
            {
                Check(step < script.Length && command == script[step].Command,
                    $"Unexpected Night light command {command} at step {step}");
                return Task.FromResult(script[step++].Reply);
            }
            bool? result = NightLightBridge.Request(true, Worker).GetAwaiter().GetResult();
            Check(result == expected && step == script.Length, "Unconfirmed Night light result");
        }
        // The setter timed out but Windows applied it, or caught up on the second read.
        Verify(false, ("status", true), ("off", null), ("status", false));
        Verify(true, ("status", false), ("on", true), ("status", false), ("status", true));
        // Unknown state must not cause any speculative write or retry.
        Verify(null, ("status", null));
        Verify(null, ("status", false), ("on", true), ("status", null));
        Verify(null, ("status", true), ("off", false), ("status", true), ("status", null));
        // A driver that never applies a command cannot start a retry loop.
        Verify(null, ("status", true), ("off", false), ("status", true), ("status", true),
            ("off", false), ("status", true));
    }

    static void CheckSlowSwitch()
    {
        var read = new TaskCompletionSource<bool?>();
        int writes = 0, failures = 0;
        using var light = new NightLamp(toggle =>
        {
            if (!toggle) return read.Task;
            writes++;
            return Task.FromResult<bool?>(null);
        });
        light.Unavailable += () => failures++;
        light.RefreshStatus();
        void Step() => light.Update(default, new(-5900, -5900, 1000, 700), 1, true, false, 0, .02f);
        Step();
        light.Switch();
        Check(writes == 0, "Read and write raced");
        read.SetResult(false);
        for (int j = 0; j < 10; j++) Step();
        Check(writes == 1 && failures == 1 && light.Lit == false, "Failed write retried or faked a glow");
    }

    static void CheckUnavailable()
    {
        int writes = 0, failures = 0;
        double now = 0;
        using var lamp = new NightLamp(toggle =>
        {
            if (toggle) writes++;
            return Task.FromResult<bool?>(null);
        }, () => now);
        lamp.Unavailable += () => failures++;
        var area = new Rectangle(SystemInformation.VirtualScreen.Left - 1400,
            SystemInformation.VirtualScreen.Top - 1000, 1200, 860);
        for (int i = 0; i < 2; i++) lamp.Update(default, area, 1, true, false, 0, .02f);
        var target = lamp.Globe;
        int x = target.Bounds.Width / 2, y = target.Bounds.Height / 2;
        SendMessageW(target.Handle, 0x201, 0, x | (y << 16));
        now += .02;
        SendMessageW(target.Handle, 0x202, 0, x | ((y + 111) << 16));
        for (int i = 0; i < 250; i++) lamp.Update(default, area, 1, true, false, now += .02, .02f);
        Check(failures == 1 && writes == 1 && lamp.Lit == null && !lamp.Docked && !lamp.Active &&
            target.Bounds.Top + y == area.Top + PullCord.RestLength && lamp.Light == default,
            "An unsupported display should leave one notice and a hanging, unlit bulb");
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    [DllImport("user32.dll")]
    static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern nint SendMessageW(nint window, int message, nint wParam, nint lParam);
}
