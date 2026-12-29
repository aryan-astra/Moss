using System.Numerics;
using Moss.Windows;

internal static class PullCordChecks
{
    static readonly Vector2 Hang = new(0, PullCord.RestLength);

    public static void Run()
    {
        CheckSlide();
        foreach (int hz in new[] { 30, 60, 90, 120, 144, 240, 360, 1000 })
            CheckTugs(hz);
        foreach (int hz in new[] { 30, 60, 120, 144, 240, 360 })
        {
            CheckKeeper(hz);
            CheckRecess(hz);
            CheckSwing(hz);
            CheckThrow(hz);
            CheckRebound(hz, 120);
            CheckRebound(hz, 1950);
            CheckLongPull(hz);
            CheckInterruptions(hz);
        }
    }

    static void CheckRecess(int hz)
    {
        float dt = 1f / hz;
        foreach (bool reduced in new[] { false, true })
        {
            var rig = new PullCord();
            int clicks = 0;
            rig.Latched += () =>
            {
                Check(Vector2.Distance(rig.Center, PullCord.Dock) < 1.6f ||
                    Vector2.Distance(rig.Center, PullCord.Stow) < 1.6f, "Early latch sound");
                clicks++;
            };
            void Move(Vector2 destination)
            {
                rig.Take(rig.Center);
                Check(!rig.Drag(destination, .25f), "Parking switched the light");
                rig.Advance(dt, reduced);
                rig.Release();
                for (int i = 0; rig.Moving && i < hz * 5; i++) rig.Advance(dt, reduced);
                Check(!rig.Moving, "Latch never settled");
                CheckChain(rig);
            }

            Move(PullCord.Dock);
            Move(new(0, 14));
            CheckRest(rig, false, hz);
            Check(clicks == 0, "Tap or horizontal sweep engaged a latch");
            Move(new(0, 15));
            Check(rig.Tucked && rig.Center == PullCord.Stow && rig.Neck == PullCord.Outlet &&
                clicks == 1, "Push into the slot left exposed links or missed its sound");
            rig.SlideBase(640);
            Move(PullCord.Stow + new Vector2(4, 7));
            Check(rig.Tucked && clicks == 1, "Slide or tremor undid the latch");
            Move(PullCord.Stow + new Vector2(0, 12));
            CheckRest(rig, false, hz);
            Move(PullCord.Dock + new Vector2(-18, 2));
            Move(PullCord.Dock);
            Check(rig.Docked && clicks == 2, "Expected one keeper click on contact");
        }
    }

    static void CheckKeeper(int hz)
    {
        float dt = 1f / hz;
        var rig = new PullCord();
        CheckRest(rig, true, hz);
        // Approach from every accessible side. Diagonals distinguish a radius
        // from a rectangular hit target, and each pass starts parked again.
        foreach (var direction in new[] { -Vector2.UnitX, Vector2.UnitX, Vector2.UnitY,
            new Vector2(-.8f, .6f), new Vector2(.8f, .6f) })
        {
            rig.Take(rig.Center);
            var outside = PullCord.Dock + direction * 23;
            Check(!rig.Drag(outside, dt), "Untucking switched the light");
            Check(!rig.NearMagnet && Vector2.Distance(rig.Center, outside) < .01f,
                "Keeper attracted a bulb outside its radius");
            rig.Release();
            Settle(rig, false, hz);

            rig.Take(rig.Center);
            Check(!rig.Drag(PullCord.Dock + direction * 20, dt), "Stowing switched the light");
            Check(rig.NearMagnet && Vector2.Distance(rig.Center, PullCord.Dock) < 20,
                "No attraction inside the keeper");
            rig.Release();
            Settle(rig, true, hz);
        }
    }

    static void CheckSwing(int hz)
    {
        float dt = 1f / hz;
        var rig = new PullCord();
        foreach (int side in new[] { -1, 1 })
        {
            // Let the hand stop so only gravity can start the swing.
            var start = new Vector2(side * 60, 50);
            rig.Take(rig.Center);
            for (int i = 0; i < hz / 2; ++i)
            {
                rig.Drag(start, dt);
                rig.Advance(dt, false);
            }
            rig.Release();
            float opposite = 0, back = 0;
            for (int i = 0; rig.Moving && i < hz * 5; ++i)
            {
                rig.Advance(dt, false);
                CheckChain(rig);
                float x = side * rig.Center.X;
                if (i == 0) Check(Vector2.Distance(start, rig.Center) < PullCord.Radius, "Swing jumped on release");
                opposite = Math.Max(opposite, -x);
                if (opposite > 0) back = Math.Max(back, x);
            }
            Check(opposite > PullCord.Radius && opposite < Math.Abs(start.X) && back > 2 && back < opposite,
                $"Expected a damped swing at {hz} Hz ({side}, {opposite}, {back})");
            CheckRest(rig, false, hz);
        }
    }

    static void CheckThrow(int hz)
    {
        // Flick past the keeper after letting go. Even a throw fast enough
        // to hit the screen edge must stay free and inside the display.
        float dt = 1f / hz;
        var rig = new PullCord();
        rig.SetTravel(-70, 95, 160);
        rig.Take(rig.Center);
        rig.Drag(new(-60, PullCord.Dock.Y), .25f);
        Check(!rig.Drag(new(0, PullCord.Dock.Y), dt, release: true), "Sideways flick switched the light");
        rig.Release();
        bool crossed = false, passed = false;
        for (int i = 0; rig.Moving && i < hz * 5; ++i)
        {
            rig.Advance(dt, false);
            CheckChain(rig);
            crossed |= rig.NearMagnet;
            passed |= crossed && rig.Center.X > PullCord.Dock.X + PullCord.Radius;
            Check(rig.Center.X >= -70 + PullCord.Radius && rig.Center.X <= 95 - PullCord.Radius &&
                rig.Center.Y <= 160 - PullCord.Radius, "Thrown bulb escaped the monitor");
        }
        Check(passed, $"Throw lost momentum or stuck to the keeper at {hz} Hz");
        CheckRest(rig, false, hz);
    }

    static void CheckLongPull(int hz)
    {
        float dt = 1f / hz;
        var rig = new PullCord();
        var hand = PullCord.Dock + new Vector2(5, -3);
        rig.Take(hand);
        int clicks = 0;
        for (int i = 0; i < hz; i++)
        {
            float t = (i + 1f) / hz;
            if (rig.Drag(hand + new Vector2(-1470 * t, 1050 * t), dt)) clicks++;
            rig.Advance(dt, false);
            Check(Vector2.Distance(rig.Center, PullCord.Dock + new Vector2(-1470 * t, 1050 * t)) < .01f,
                "Grab offset slipped on a long pull");
            CheckChain(rig);
        }
        Check(clicks == 0, "A sustained fast diagonal pull switched the light");
        rig.Release();
        Settle(rig, false, hz);
        rig.Take(rig.Center);
        Check(rig.Drag(new(-50, 164), dt, release: true), "Missing second pull");
        Check(!rig.Drag(new(0, 62), dt) && !rig.Drag(new(0, 256), dt), "Reversal double-clicked");
        rig.Release();
        Settle(rig, false, hz);
    }

    static void CheckInterruptions(int hz)
    {
        float dt = 1f / hz;
        var rig = new PullCord();
        rig.Take(rig.Center);
        rig.Drag(new(50, 28), dt);
        rig.Cancel();
        CheckRest(rig, true, hz);
        rig.Take(rig.Center);
        rig.Drag(new(-180, 280), dt);
        rig.Cancel();
        CheckRest(rig, false, hz);

        rig.Take(rig.Center);
        rig.Drag(new(120, 280), dt);
        rig.Release();
        rig.Advance(dt, false);
        rig.Advance(dt, true);
        CheckRest(rig, false, hz);
        rig.Take(rig.Center);
        rig.Drag(PullCord.Dock, dt);
        rig.Advance(dt, true);
        rig.Release();
        CheckRest(rig, true, hz);
        rig.Take(rig.Center);
        rig.Drag(new(0, 280), dt);
        rig.Advance(dt, true);
        rig.Release();
        CheckRest(rig, false, hz);
    }

    static void Settle(PullCord rig, bool docked, int hz)
    {
        for (int i = 0; rig.Moving && i < hz * 5; ++i)
        {
            rig.Advance(1f / hz, false);
            CheckChain(rig);
        }
        CheckRest(rig, docked, hz);
    }

    static void CheckRest(PullCord rig, bool docked, int hz)
    {
        Check(!rig.Held && !rig.Moving && rig.Docked == docked && rig.Center == (docked ? PullCord.Dock : Hang),
            $"Expected {(docked ? "parked" : "hanging")} at {hz} Hz, got {rig.Center}");
        CheckChain(rig);
    }

    static void CheckChain(PullCord rig)
    {
        Check(rig.Center.Y >= PullCord.Dock.Y && float.IsFinite(rig.Tilt), "Unstable pendulum");
        Check(rig.Neck.Y >= 1.99f, "Socket clipped the ceiling");
        var links = rig.Points;
        Check(links[0] == PullCord.Outlet && Vector2.Distance(links[^1], rig.Neck) < .01f, "Unpinned cord");
        for (int j = 1; j < links.Length; j++)
            Check(float.IsFinite(links[j].LengthSquared()) && links[j].Y > -38,
                "Unstable cord link");
    }

    static void CheckSlide()
    {
        var rig = new PullCord();
        rig.SlideBase(70);
        Check(rig.Docked && !rig.Moving && rig.Center == PullCord.Dock, "Magnet lost its parked bulb");
        rig.Take(rig.Center);
        rig.Drag(new(0, PullCord.RestLength), .04f);
        rig.Release();
        rig.Advance(.01f, true);
        rig.SetTravel(-24, 1000, 700);
        rig.SlideBase(65);
        rig.Advance(.001f, false);
        Check(rig.Center.X < -8 && rig.Center.X >= -24 + PullCord.Radius, "Sliding weight escaped the monitor");
        Check(Vector2.Distance(rig.Points[^1], rig.Points[^2]) < 7, "Last chain link stretched at high refresh");
        bool passed = false;
        for (int i = 0; i < 720 && rig.Moving; ++i)
        {
            rig.Advance(1f / 120, false);
            passed |= rig.Center.X > 1;
        }
        Check(!rig.Docked && passed && !rig.Moving && rig.Center.X == 0, "No swing after moving the base");

        // Move the rail to the right margin during the magnet's return.
        // At 360 Hz we can present a frame before the next 240 Hz solver step.
        rig = new PullCord();
        rig.SetTravel(-500, 1420, 1080);
        rig.Take(rig.Center);
        rig.Drag(new(78, 14), .25f);
        rig.Release();
        rig.SetTravel(-1844, 76, 1080);
        rig.SlideBase(1344);
        rig.Advance(1f / 360, false);
        Check(rig.Center.X + PullCord.Radius <= 76, "Returning magnet clipped the bulb between ticks");
    }

    static void CheckRebound(int hz, int distance)
    {
        float dt = 1f / hz;
        var rig = new PullCord();
        var p = Hang + Vector2.UnitY * distance;
        rig.Take(rig.Center);
        rig.Drag(p, dt);
        for (int j = 0; j < hz; ++j)
        {
            rig.Drag(p, dt);
            rig.Advance(dt, false);
        }
        rig.Release();
        float lowest = distance, rebound = 0, wound = float.PositiveInfinity;
        for (int j = 0; rig.Moving && j < hz * 4; ++j)
        {
            rig.Advance(dt, false);
            CheckChain(rig);
            float gap = rig.Center.Y - Hang.Y;
            if (gap < 32) wound = Math.Min(wound, (j + 1) * dt);
            if (j == 0) Check(distance - gap <= 4000 * dt * dt + .15f, "Massless reel launch");
            lowest = Math.Min(lowest, gap);
            // A low-rate display can skip the exact impact sample.
            if (gap > lowest) rebound = Math.Max(rebound, gap);
        }
        CheckRest(rig, false, hz);
        Check(wound < (distance < 200 ? .17f : .51f),
            $"Slow return at {hz} Hz ({distance} px in {wound}s)");
        Check(lowest is < -8 and > -24 && rebound is > 1 and < 7,
            $"Uncontrolled bounce at {hz} Hz ({distance}, {lowest}, {rebound})");
    }

    static void CheckTugs(int hz)
    {
        float dt = 1f / hz;
        var rig = new PullCord();
        var start = rig.Center;
        rig.Take(start);
        for (int i = 1; i <= hz; ++i)
        {
            float t = i * dt;
            // Even the fast middle of a full-screen pull has a gradual onset.
            float y = 970 * (1 - MathF.Cos(t * MathF.PI));
            Check(!rig.Drag(start + new Vector2(0, y), dt), $"Smooth stretch clicked at {hz} Hz");
        }
        for (int i = 1; i <= hz; ++i)
            Check(!rig.Drag(start + new Vector2(0, 1940 - 500 * i * dt), dt), "Reverse movement clicked");
        var middle = start + new Vector2(0, 1440);
        for (int i = 0; i < hz / 3; ++i)
            Check(!rig.Drag(middle, dt), "A stationary hand clicked");
        int count = 0;
        for (int repeat = 0; repeat < 2; ++repeat)
        for (int i = 1; i <= hz / 3; ++i)
            if (rig.Drag(middle + new Vector2(0, Math.Min(72, 1150 * i * dt)), dt)) count++;
        Check(count == 1, $"A sharp tug after a long stretch must click once at {hz} Hz");

        rig.Cancel();
        start = rig.Center;
        rig.Take(start);
        for (int i = 1; i <= hz * 3; ++i)
            Check(!rig.Drag(start + new Vector2(0, 500 * i * dt), dt), "Steady hand clicked");
        Check(!rig.Drag(start + new Vector2(400, 1570), dt), "Sideways jerk clicked");
        Check(!rig.Drag(start + new Vector2(400, 1740), .3f), "A stalled frame clicked");
        rig.Cancel();
        start = rig.Center;
        rig.Take(start);
        Check(!rig.Drag(start + new Vector2(0, 33), dt), "Incidental bump clicked");
        Check(rig.Drag(start + new Vector2(0, 74), dt, release: true), $"Quick downward jerk missed at {hz} Hz");
    }

    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }
}
