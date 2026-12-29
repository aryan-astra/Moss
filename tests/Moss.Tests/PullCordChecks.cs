using System.Numerics;
using Moss.Windows;

internal static class PullCordChecks
{
    public static void Run()
    {
        foreach (int hz in new[] { 30, 60, 120, 144, 240, 360 })
        {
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
            Check(clicks == 1, "One drag must click exactly once");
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
            Check(rig.Drag(new(-50, 164), dt), "Missing second pull");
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
                    Check(rig.Center.Y >= 16 && float.IsFinite(rig.Tilt), "Unstable pendulum");
                    CheckChain();
                }
                Check(rig.Docked == docked && !rig.Moving &&
                    rig.Center == (docked ? PullCord.Dock : new Vector2(0, PullCord.RestLength)),
                    $"Did not settle at {hz} Hz");
            }

            void CheckChain()
            {
                var links = rig.Points;
                Check(links[0] == default && Vector2.Distance(links[^1], rig.Neck) < .01f, "Unpinned cord");
                for (int j = 1; j < links.Length; j++)
                    Check(float.IsFinite(links[j].LengthSquared()) && links[j].Y > -38,
                        "Unstable cord link");
            }
        }
    }

    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }
}
