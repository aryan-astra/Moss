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
            int writes = 0;
            Exercise(scale, toggle =>
            {
                if (toggle)
                {
                    writes++;
                    lit = !lit;
                }
                return Task.FromResult<bool?>(lit);
            });
            Check(!lit && writes == 2, "Expected exactly two switch requests");
        }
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
        void Stretch(bool lit)
        {
            Point start = Center();
            var end = new Point(start.X, area.Bottom - 24);
            Send(0x201, start);
            for (int i = 1; i <= 180; ++i)
            {
                var y = start.Y + (int)((end.Y - start.Y) * (.5 - .5 * Math.Cos(Math.PI * i / 180)));
                Frame(new(start.X, y), Buttons.Left);
            }
            Send(0x202, end);
            Frame(end);
            Rest();
            Check(lamp.Lit == lit && Center() == start, "Slow full-height pull changed the switch");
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
            Check(grip.Held, "Grip did not acquire capture");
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
            Send(0x201, start);
            Check(target.Held, "Native bulb handle did not acquire capture");
            // A short downward flick, braking while the grip is still held.
            Point flick = new(start.X, start.Y + (int)(82 * scale));
            for (int i = 1; i <= 18; ++i)
                Frame(new(start.X, start.Y + (flick.Y - start.Y) * Math.Min(i, 8) / 8), Buttons.Left);
            Point bottom = new(area.Right - 30, area.Bottom - 43);
            for (int j = 1; j <= 16; j++)
            {
                Point p = new(flick.X + (bottom.X - flick.X) * j / 16, flick.Y + (bottom.Y - flick.Y) * j / 16);
                var result = Frame(p, Buttons.Left);
                Check(result.Pressed == 0 && result.Held == 0, "Bulb press also reached the pet");
            }
            Check(target.HitTest(bottom), "Globe failed to follow a diagonal pull");
            Send(0x202, bottom);
            Check(!target.Held, "Release kept capture");
            Frame(bottom);
        }

        Frame(area.Location);
        WaitFor(false);
        var dock = Center();
        Check(lamp.Docked && target.HitTest(dock), "Unparked default");
        Check(lamp.Light == default, "Unlit lamp emitted light");
        Slide();
        Check(!target.HitTest(new(dock.X - (int)(56 * scale), dock.Y)), "Cord blocked the desktop");
        var ordinary = Frame(area.Location, Buttons.Left);
        Check(ordinary.Pressed == Buttons.Left && ordinary.Held == Buttons.Left, "Ordinary clicks intercepted");
        Send(0x201, dock);
        Frame(new(dock.X, dock.Y + 10), Buttons.Left);
        Send(0x01f, dock); // WM_CANCELMODE
        Frame(area.Location);
        Check(!target.Held && lamp.Docked && !lamp.Lit!.Value, "Cancellation triggered a pull");

        Send(0x201, dock);
        now += .30;
        Point resume = new(dock.X, dock.Y + (int)(150 * scale));
        Frame(resume, Buttons.Left);
        Send(0x202, resume);
        Frame(resume);
        Rest();
        Check(lamp.Lit == false && switches == 0, "A delayed input sample switched the light");

        Stretch(false);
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
        Check(!lamp.Docked && switches == 1, "First pull did not leave the bulb hanging");
        Check(lamp.Light.Heat == 1 && lamp.Light.Dpi == scale &&
            Vector2.Distance(lamp.Light.Source, new Vector2(Center().X, Center().Y + 5 * scale)) <= 1,
            "The source did not follow the illuminated diffuser");
        Stretch(true);
        Pull();
        WaitFor(false);
        Rest();
        Check(lamp.Docked && Center() == dock && switches == 2, "Second pull did not return to the magnet");

        Send(0x201, dock);
        Frame(dock, Buttons.Left, false);
        Check(target.Bounds.IsEmpty && !target.Held && lamp.Mount.Bounds.IsEmpty && lamp.Light == default,
            "Hidden light intercepted a press or kept lighting pets");
        var foreground = GetForegroundWindow();
        Check(foreground != target.Handle && foreground != lamp.Handle, "Lamp stole focus");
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
        using var lamp = new NightLamp(toggle =>
        {
            if (toggle) writes++;
            return Task.FromResult<bool?>(null);
        });
        lamp.Unavailable += () => failures++;
        var area = new Rectangle(SystemInformation.VirtualScreen.Left - 1400,
            SystemInformation.VirtualScreen.Top - 1000, 1200, 860);
        for (int i = 0; i < 2; i++) lamp.Update(default, area, 1, true, false, 0, .02f);
        var target = lamp.Globe;
        int x = target.Bounds.Width / 2, y = target.Bounds.Height / 2;
        SendMessageW(target.Handle, 0x201, 0, x | (y << 16));
        SendMessageW(target.Handle, 0x202, 0, x | ((y + 111) << 16));
        for (int i = 0; i < 250; i++) lamp.Update(default, area, 1, true, false, i * .02, .02f);
        Check(failures == 1 && writes == 1 && lamp.Lit == null && lamp.Docked && !lamp.Active,
            "An unsupported display should leave one notice and a parked, unlit bulb");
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
