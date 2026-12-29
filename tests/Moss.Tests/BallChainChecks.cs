using System.Drawing.Imaging;
using System.Numerics;
using Moss.Windows;

internal static class BallChainChecks
{
    static PullCord Released(int side)
    {
        const float dt = 1f / 120;
        var cord = new PullCord();
        cord.Take(cord.Center);
        for (int i = 1; i <= 60; ++i)
        {
            cord.Drag(Vector2.Lerp(PullCord.Dock, new(37 * side, 72), i / 60f), dt);
            cord.Advance(dt, false);
        }
        cord.Release();
        cord.Advance(dt, false);
        return cord;
    }

    internal static void Run(LampArt lamp)
    {
        foreach (int hz in new[] { 30, 120, 360 }) CheckFlex(hz);
        using var image = new Bitmap(640, 400, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.TranslateTransform(320, 0);
        g.ScaleTransform(4, 4);
        foreach (var cord in new[] { new PullCord(), Released(-1), Released(1) })
        {
            g.Clear(Color.Transparent);
            lamp.Draw(g, cord, 0, false);
            var chain = lamp.Chain;
            CheckSpacing(chain, cord);
            // A smooth sampled path can still leave a kink in the short pin
            // entering the socket. Measure the visible links from the bulb up.
            var pins = chain.Pins;
            var tangent = Vector2.Normalize(cord.Neck - cord.Center);
            for (int i = 1; i < pins.Length; i++)
            {
                var next = Vector2.Normalize(pins[i] - pins[i - 1]);
                // The shorter parked loop bends more sharply. In the released
                // pose allow 10 degrees at the socket and 22 between links.
                float limit = cord.Docked ? .90f : i == 1 ? .985f : .93f;
                if (!(Vector2.Dot(tangent, next) >= limit))
                    throw new Exception($"Sharp chain bend at {pins[i - 1]} for {cord.Center}");
                tangent = next;
                // Sample the steel roughly once per device pixel.
                for (int j = 0; j <= 18; j++)
                    CheckPixel(Vector2.Lerp(pins[i - 1], pins[i], j / 18f));
            }
            if (-tangent.Y < (cord.Docked ? .90f : .985f))
                throw new Exception($"Chain leaves the plate sideways for {cord.Center}");
            foreach (var bead in chain.Beads)
            {
                // One logical pixel from the centre is outside the wire.
                CheckPixel(bead + Vector2.UnitX);
                CheckPixel(bead - Vector2.UnitX);
                CheckPixel(bead + Vector2.UnitY);
                CheckPixel(bead - Vector2.UnitY);
            }
        }

        void CheckPixel(Vector2 p)
        {
            if (image.GetPixel((int)(320 + p.X * 4), (int)(p.Y * 4)).A < 120)
                throw new Exception($"Missing steel at {p}");
        }
    }

    static void CheckFlex(int hz)
    {
        float dt = 1f / hz;
        var cord = new PullCord();
        var chain = new BallChain();
        cord.Take(cord.Center);
        // Measure an actual bead after smoothing, relative to the chord.
        // Swinging the entire bulb and chain as a rigid rod must not count.
        float Offset()
        {
            cord.Advance(dt, false);
            chain.Update(cord);
            CheckSpacing(chain, cord);
            var axis = Vector2.Normalize(cord.Neck - PullCord.Outlet);
            var bead = chain.Beads[chain.Beads.Length / 2];
            return Vector2.Dot(bead - PullCord.Outlet, new(axis.Y, -axis.X));
        }

        foreach (bool sideways in new[] { true, false })
        {
            Vector2 from = sideways ? new(-72, 246) : new(0, 100);
            Vector2 to = sideways ? new(72, 246) : new(0, 246);
            cord.Drag(from, .25f);
            cord.Advance(dt, true);
            float lag = 0, rebound = 0;
            for (int i = 1; i <= hz / 6; i++)
            {
                cord.Drag(Vector2.Lerp(from, to, i * 6f / hz), dt);
                lag = Math.Min(lag, Offset());
            }
            for (int i = 0; i < hz; i++)
            {
                cord.Drag(to, dt);
                rebound = Math.Max(rebound, Offset());
            }
            if (lag > -4 || rebound < 2 || !sideways && Math.Abs(Offset()) > .15f)
                throw new Exception($"Missing or undamped chain motion at {hz} Hz ({from}, {lag}, {rebound})");
        }

        cord.Release();
        float returning = 0;
        for (int i = 0; i < hz && cord.Center.Y > 150 && cord.Moving; i++)
            returning = Math.Max(returning, Math.Abs(Offset()));
        if (returning < 2) throw new Exception($"Rigid chain during retraction at {hz} Hz");

        cord.Take(cord.Center);
        cord.Advance(dt, true);
        for (int i = 0; i < hz / 4; i++)
            if (Math.Abs(Offset()) > .01f)
                throw new Exception($"Reduced motion retained the previous recoil at {hz} Hz");

        cord.Drag(PullCord.Stow, dt);
        cord.Release();
        for (int i = 0; i < hz && cord.Moving; i++) cord.Advance(dt, false);
        chain.Update(cord);
        CheckSpacing(chain, cord);
        if (!cord.Tucked || cord.Neck != PullCord.Outlet || !chain.Beads.IsEmpty)
            throw new Exception("The chain did not retract into the ceiling slot");

        // A fast reversal can leave the fitting pointing up at the ceiling.
        cord.Take(cord.Center);
        for (int i = 0; i <= hz / 3; i++)
        {
            cord.Drag(new(600 - 3600 * i * dt, PullCord.Dock.Y), dt);
            cord.Advance(dt, false);
            chain.Update(cord);
            foreach (var point in chain.Points)
                if (point.Y < Math.Min(2, cord.Neck.Y) - .01f)
                    throw new Exception("A sideways flick carried the chain above the ceiling");
        }
    }

    internal static void CheckSpacing(BallChain chain, PullCord cord)
    {
        var path = chain.Points;
        var beads = chain.Beads;
        if (path[0] != PullCord.Outlet || path[^1] != cord.Neck ||
            chain.Pins[0] != cord.Neck || chain.Pins[^1] != PullCord.Outlet)
            throw new Exception("Chain detached from the ceiling or bulb");

        // Check distance along the turn. A chord across a bend can be
        // shorter even when the bead pitch is uniform.
        Span<double> arc = stackalloc double[path.Length];
        arc[^1] = 0;
        for (int i = path.Length - 2; i >= 0; --i)
            arc[i] = arc[i + 1] + Vector2.Distance(path[i], path[i + 1]);
        if (beads.Length != Math.Ceiling(arc[0] / BallChain.Pitch - .45))
            throw new Exception($"Wrong bead count at {cord.Center}");
        int k = path.Length - 2;
        for (int j = 0; j < beads.Length; ++j)
        {
            double target = (j + .45) * BallChain.Pitch;
            while (k > 0 && arc[k] < target) --k;
            float t = (float)((target - arc[k + 1]) / (arc[k] - arc[k + 1]));
            var expected = Vector2.Lerp(path[k + 1], path[k], t);
            if (!(Vector2.Distance(beads[j], expected) < .01f))
                throw new Exception($"Bead {j} drifted off pitch at {cord.Center}");
        }
    }

    internal static void Export(LampArt lamp, string folder)
    {
        using var board = new Bitmap(1440, 840);
        using var g = Graphics.FromImage(board);
        g.Clear(Color.White);
        using var dark = new SolidBrush(Color.FromArgb(27, 28, 30));
        g.FillRectangle(dark, 0, 420, 1440, 420);
        var poses = new[] { Released(-1), Released(1) };
        for (int row = 0; row < 2; ++row)
        for (int i = 0; i < poses.Length; ++i)
        {
            Draw(1, 80 + i * 180, 0);
            Draw(1.25f, 80 + i * 180, 110);
            Draw(1.5f, 80 + i * 180, 245);
            Draw(4, 624 + i * 520, 0);

            void Draw(float scale, int x, int y)
            {
                var state = g.Save();
                g.TranslateTransform(x, row * 420 + y);
                g.ScaleTransform(scale, scale);
                lamp.Draw(g, poses[i], 0, false);
                g.Restore(state);
            }
        }
        board.Save(Path.Combine(folder, "bulb-bend.png"), ImageFormat.Png);
    }
}
