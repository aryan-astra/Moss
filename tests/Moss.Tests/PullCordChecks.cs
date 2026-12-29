using System.Numerics;
using Moss.Windows;

internal static class PullCordChecks
{
    public static void Run()
    {
        CheckSlide();
        foreach (int hz in new[] { 30, 60, 90, 120, 144, 240, 360, 1000 })
            CheckTugs(hz);
        foreach (int hz in new[] { 30, 60, 120, 144, 240, 360 })
        {
            CheckRebound(hz, 120);
            CheckRebound(hz, 1950);
            float dt = 1f / hz;
            var rig = new PullCord();
            Check(rig.Docked && !rig.Moving && rig.Center == PullCord.Dock, "Default keeper");
            rig.Take(rig.Center);
            Check(!rig.Drag(PullCord.Dock + new Vector2(53, 5), dt), "Sideways tap switched the display");
            rig.Release(false);
            Settle(true);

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
                CheckChain();
            }
            Check(clicks == 0, "A sustained fast diagonal pull switched the light");
            rig.Release(true);
            Settle(false);

            // The user can park a lit bulb, and unpark it without
            // switching by dragging it sideways below the keeper.
            rig.Take(rig.Center);
            Check(!rig.Drag(PullCord.Dock - new Vector2(17, 0), dt), "Stowing switched the light");
            rig.Release(true);
            Settle(true);
            rig.Take(rig.Center);
            Check(!rig.Drag(new(15, 43), dt), "Untucking switched the light");
            rig.Release(true);
            Settle(false);
            rig.Take(rig.Center);
            Check(rig.Drag(new(-50, 164), dt, release: true), "Missing second pull");
            Check(!rig.Drag(new(0, 62), dt) && !rig.Drag(new(0, 256), dt), "Reversal double-clicked");
            rig.Release(false);
            Settle(true);
            rig.Take(rig.Center);
            rig.Drag(new(50, 28), dt);
            rig.Cancel();
            Check(!rig.Held && rig.Docked && !rig.Moving, "Lost capture left a live cord");
            rig.Take(rig.Center);
            rig.Drag(new(0, 280), dt);
            rig.Advance(dt, true);
            rig.Release(true);
            Check(!rig.Moving && !rig.Docked, "Reduced motion overshot the resting position");

            void Settle(bool docked)
            {
                for (int i = 0; rig.Moving && i < hz * 5; ++i)
                {
                    rig.Advance(dt, false);
                    Check(rig.Center.Y >= PullCord.Dock.Y && float.IsFinite(rig.Tilt), "Unstable pendulum");
                    CheckChain();
                }
                Check(rig.Docked == docked && !rig.Moving &&
                    rig.Center == (docked ? PullCord.Dock : new Vector2(0, PullCord.RestLength)),
                    $"Did not settle at {hz} Hz");
            }

            void CheckChain()
            {
                var links = rig.Points;
                Check(links[0] == PullCord.Outlet && Vector2.Distance(links[^1], rig.Neck) < .01f, "Unpinned cord");
                for (int j = 1; j < links.Length; j++)
                    Check(float.IsFinite(links[j].LengthSquared()) && links[j].Y > -38,
                        "Unstable cord link");
            }
        }
    }

    static void CheckSlide()
    {
        var rig = new PullCord();
        rig.SlideBase(70);
        Check(rig.Docked && !rig.Moving && rig.Center == PullCord.Dock, "Magnet lost its parked bulb");
        rig.Take(rig.Center);
        rig.Drag(new(0, PullCord.RestLength), .04f);
        rig.Release(true);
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
    }

    static void CheckRebound(int hz, int distance)
    {
        float dt = 1f / hz;
        foreach (bool park in new[] { true, false })
        {
            var rig = new PullCord();
            Vector2 rest = park ? PullCord.Dock : new(0, PullCord.RestLength);
            var p = rest + Vector2.UnitY * distance;
            rig.Take(rig.Center);
            rig.Drag(p, dt);
            for (int j = 0; j < hz; ++j)
            {
                rig.Drag(p, dt);
                rig.Advance(dt, false);
            }
            rig.Release(!park);
            float lowest = distance, rebound = 0;
            for (int j = 0; rig.Moving && j < hz * 4; ++j)
            {
                rig.Advance(dt, false);
                float gap = rig.Center.Y - rest.Y;
                if (j == 0) Check(distance - gap <= 4000 * dt * dt + .15f, "Massless reel launch");
                lowest = Math.Min(lowest, gap);
                // A low-rate display can skip the exact impact sample.
                if (gap > lowest) rebound = Math.Max(rebound, gap);
            }
            Check(!rig.Moving && rig.Center == rest, "Unsettled reel");
            Check(park ? lowest >= 0 && rebound is > 2 and < 8
                : lowest is < -8 and > -24 && rebound is > 1 and < 7,
                $"Uncontrolled bounce at {hz} Hz ({distance}, {park}, {lowest}, {rebound})");
        }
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
        rig.Take(start);
        for (int i = 1; i <= hz * 3; ++i)
            Check(!rig.Drag(start + new Vector2(0, 500 * i * dt), dt), "Steady hand clicked");
        Check(!rig.Drag(start + new Vector2(400, 1570), dt), "Sideways jerk clicked");
        Check(!rig.Drag(start + new Vector2(400, 1740), .3f), "A stalled frame clicked");
        rig.Cancel();
        rig.Take(start);
        Check(!rig.Drag(start + new Vector2(0, 33), dt), "Incidental bump clicked");
        Check(rig.Drag(start + new Vector2(0, 74), dt, release: true), $"Quick downward jerk missed at {hz} Hz");
    }

    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }
}
