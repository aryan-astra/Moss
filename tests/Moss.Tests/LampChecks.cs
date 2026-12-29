using System.Drawing.Imaging;
using System.Numerics;
using Moss.Windows;

internal static class LampChecks
{
    static PullCord Scene(int frame)
    {
        var cord = new PullCord();
        if (frame == 0) return cord;
        cord.Take(cord.Center);
        for (int j = 1; j <= 48; ++j)
        {
            cord.Drag(Vector2.Lerp(PullCord.Dock, new(-55, 136), j / 48f), 1f / 120);
            cord.Advance(1f / 120, false);
        }
        if (frame == 1) return cord;
        cord.Release();
        for (int i = 0; cord.Moving && i < 600; i++) cord.Advance(1f / 120, false);
        return cord;
    }

    internal static void Run()
    {
        using var lamp = new LampArt();
        using var image = new Bitmap(248, 222, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.TranslateTransform(100, 10);
        foreach (int frame in new[] { 0, 1, 2, 0 })
        {
            g.Clear(Color.Transparent);
            var cord = Scene(frame);
            lamp.Draw(g, cord, frame == 0 ? 0 : 1, false);
            if (image.GetPixel(100, 12).A < 160 || image.GetPixel(100 + (int)PullCord.Dock.X, 12).A < 160)
                throw new Exception("Detached anchor or magnet");
            int x = (int)Math.Round(100 + cord.Center.X), y = (int)Math.Round(10 + cord.Center.Y);
            if (frame == 0 && image.GetPixel(x + 5, y).A is < 100 or > 218)
                throw new Exception("Glass must remain translucent when off");
            if (frame == 2)
            {
                var glow = image.GetPixel(x + 24, y);
                if (glow.A is < 12 or > 120 || glow.R <= glow.B)
                    throw new Exception("Missing warm falloff outside the bulb");
            }
            if (image.GetPixel(0, 0).A != 0 || image.GetPixel(200, 175).A != 0)
                throw new Exception("Lamp drew over transparent space");
            if (frame == 0)
            {
                g.Clear(Color.Transparent);
                lamp.Draw(g, cord, 0, true);
                if (image.GetPixel(x, y + 11).A != 0 || image.GetPixel(x + 11, y).A != 0)
                    throw new Exception("Hover painted outside the metal housing");
            }
        }
        CheckMetal(lamp);
        BallChainChecks.Run(lamp);
        foreach (float scale in new[] { 1f, 1.25f })
        foreach (int direction in new[] { -1, 1 })
            CheckLongCord(lamp, scale, direction);
    }

    static void CheckMetal(LampArt lamp)
    {
        using var image = new Bitmap(400, 440, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.TranslateTransform(100, 0);
        g.ScaleTransform(4, 4);
        var cord = Scene(2);
        lamp.Draw(g, cord, 0, false);
        // Just outside the connector pins there must be separate round links.
        int beads = 0;
        bool solid = false;
        for (int y = 48; y < 264; ++y)
        {
            bool bead = image.GetPixel(104, y).A >= 120;
            if (bead && !solid) beads++;
            solid = bead;
        }
        if (beads is < 12 or > 14) throw new Exception($"Lost chain pitch ({beads} beads)");
        int cy = (int)cord.Center.Y * 4;
        int low = 255, high = 0;
        for (int y = cy - 28; y <= cy; ++y)
        for (int x = 82; x < 118; ++x)
        {
            var metal = image.GetPixel(x, y);
            low = Math.Min(low, metal.G);
            high = Math.Max(high, metal.G);
        }
        if (low > 72 || high < 222) throw new Exception("Steel lost its reflective bands");
        g.Clear(Color.Transparent);
        lamp.Draw(g, cord, 1, false);
        var lens = image.GetPixel(100, cy + 20);
        if (lens.A < 250 || lens.R < 245 || lens.G < 182 || lens.B > 224)
            throw new Exception("Lit diffuser lost its warm emission");

        // Reusing a gradient must follow both the dimmer and the next
        // layer's origin without fading the original on subsequent frames.
        var full = image.GetPixel(196, cy + 20);
        g.Clear(Color.Transparent);
        lamp.Draw(g, cord, .4f, false);
        var dim = image.GetPixel(196, cy + 20);
        if (dim.A == 0 || dim.A >= full.A)
            throw new Exception("Halo did not follow the dimmer");
        g.Clear(Color.Transparent);
        g.TranslateTransform(10, 0);
        lamp.Draw(g, cord, 1, false);
        if (image.GetPixel(236, cy + 20) != full)
            throw new Exception("Moving a layer left the halo behind");
    }

    static void CheckLongCord(LampArt lamp, float scale, int direction)
    {
        // A narrow crop must not shear the ball chain or clip the halo where
        // adjacent windows meet. Compare against one full-size painting.
        var desktop = new Rectangle(-1500, -930, 1440, 900);
        Vector2 anchor = new(desktop.Left + (direction < 0 ? 1100 : 340), desktop.Top);
        var cord = new PullCord();
        cord.Take(cord.Center);
        for (int j = 1; j <= 24; ++j)
        {
            cord.Drag(Vector2.Lerp(PullCord.Dock, new(direction * 752, 617), j / 24f), 1f / 120);
            cord.Advance(1f / 120, false);
            lamp.Chain.Update(cord);
            BallChainChecks.CheckSpacing(lamp.Chain, cord);
        }
        Span<Rectangle> bands = stackalloc Rectangle[LampLayout.MaxBands];
        int count = LampLayout.Measure(cord, true, anchor, scale, desktop, bands, lamp.Chain);
        using var full = new Bitmap(desktop.Width, desktop.Height, PixelFormat.Format32bppPArgb);
        using var joined = new Bitmap(desktop.Width, desktop.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(full))
        {
            g.TranslateTransform(anchor.X - desktop.Left, 0);
            g.ScaleTransform(scale, scale);
            lamp.Draw(g, cord, 1, false);
        }
        int area = 0;
        using (var g = Graphics.FromImage(joined))
        for (int i = 0; i < count; ++i)
        {
            var band = bands[i];
            if (!desktop.Contains(band) || i > 0 && bands[i - 1].Bottom > band.Top)
                throw new Exception("Cord bands must be disjoint and stay on the active display");
            area += band.Width * band.Height;
            using var region = new Bitmap(band.Width, band.Height, PixelFormat.Format32bppPArgb);
            using (var layer = Graphics.FromImage(region))
            {
                layer.TranslateTransform(anchor.X - band.X, anchor.Y - band.Y);
                layer.ScaleTransform(scale, scale);
                lamp.Draw(layer, cord, 1, false, (band.Top - anchor.Y) / scale, (band.Bottom - anchor.Y) / scale);
            }
            g.DrawImageUnscaled(region, band.Left - desktop.Left, band.Top - desktop.Top);
        }
        if (count < 2 || area >= desktop.Width * desktop.Height / 3)
            throw new Exception("Diagonal pull repainted empty desktop pixels");
        var reference = PortraitChecks.Copy(full);
        var actual = PortraitChecks.Copy(joined);
        for (int i = 0; i < reference.Length; ++i)
            if (Math.Abs((reference[i] >>> 24) - (actual[i] >>> 24)) > 24)
                throw new Exception($"Broken cord at {i % desktop.Width},{i / desktop.Width} for {cord.Center} at {scale}×");
    }

    internal static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        Run();
        using var lamp = new LampArt();
        BallChainChecks.Export(lamp, folder);
        using var board = new Bitmap(1500, 1000);
        using var g = Graphics.FromImage(board);
        for (int j = 0; j < 2; j++)
        for (int i = 0; i < 3; i++)
        {
            var save = g.Save();
            g.TranslateTransform(i * 500, j * 500);
            g.SetClip(new Rectangle(0, 0, 500, 500));
            using var bg = new SolidBrush(j == 0 ? Color.FromArgb(238, 242, 234) : Color.FromArgb(28, 42, 47));
            g.FillRectangle(bg, 0, 0, 500, 500);
            g.TranslateTransform(i == 0 ? 164 : 250, 0);
            g.ScaleTransform(3, 3);
            lamp.Draw(g, Scene(i), i == 0 ? 0 : 1, false);
            g.Restore(save);
        }
        board.Save(Path.Combine(folder, "bulb.png"), ImageFormat.Png);
        using var native = new Bitmap(560, 288);
        using var display = Graphics.FromImage(native);
        for (int row = 0; row < 2; row++)
        {
            using var paper = new SolidBrush(row == 0 ? Color.White : Color.FromArgb(27, 28, 30));
            display.FillRectangle(paper, 0, row * 144, 560, 144);
            var origin = display.Save();
            display.SetClip(new Rectangle(0, row * 144, 560, 144));
            display.TranslateTransform(40, row * 144);
            lamp.Draw(display, Scene(0), 0, false);
            display.TranslateTransform(137, 0);
            lamp.Draw(display, Scene(0), 1, false);
            display.TranslateTransform(137, 0);
            lamp.Draw(display, Scene(2), 0, false);
            display.TranslateTransform(137, 0);
            lamp.Draw(display, Scene(2), 1, false);
            display.Restore(origin);
        }
        native.Save(Path.Combine(folder, "bulb-100.png"), ImageFormat.Png);
    }
}
