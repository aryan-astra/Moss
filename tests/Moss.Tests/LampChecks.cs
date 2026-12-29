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
        cord.Release(true);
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
            if (image.GetPixel(100, 12).A < 160 || image.GetPixel(186, 12).A < 160)
                throw new Exception("Detached anchor or magnet");
            int x = (int)Math.Round(100 + cord.Center.X), y = (int)Math.Round(10 + cord.Center.Y);
            if (frame == 0 && image.GetPixel(x, y + 5).A is < 20 or > 150)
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
                if (image.GetPixel(x, y + 24).A < 160 || image.GetPixel(x + 18, y + 3).A != 0)
                    throw new Exception("Hover should suggest pulling without lighting the bulb");
            }
        }
        CheckLongCord(lamp);
    }

    static void CheckLongCord(LampArt lamp)
    {
        // A narrow crop must not shear the braid or clip the halo where
        // adjacent windows meet. Compare against one full-size painting.
        const float scale = 1.25f;
        var desktop = new Rectangle(-1500, -930, 1440, 900);
        Vector2 anchor = new(desktop.Left + 1100, desktop.Top);
        var cord = new PullCord();
        cord.Take(cord.Center);
        for (int j = 1; j <= 24; ++j)
        {
            cord.Drag(Vector2.Lerp(PullCord.Dock, new(-752, 617), j / 24f), 1f / 120);
            cord.Advance(1f / 120, false);
        }
        Span<Rectangle> bands = stackalloc Rectangle[LampLayout.MaxBands];
        int count = LampLayout.Measure(cord, true, anchor, scale, desktop, bands);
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
                throw new Exception($"Broken cord at {i % desktop.Width},{i / desktop.Width}");
    }

    internal static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        Run();
        using var lamp = new LampArt();
        using var board = new Bitmap(1500, 800);
        using var g = Graphics.FromImage(board);
        for (int j = 0; j < 2; j++)
        for (int i = 0; i < 3; i++)
        {
            var save = g.Save();
            g.TranslateTransform(i * 500, j * 400);
            g.SetClip(new Rectangle(0, 0, 500, 400));
            using var bg = new SolidBrush(j == 0 ? Color.FromArgb(238, 242, 234) : Color.FromArgb(28, 42, 47));
            g.FillRectangle(bg, 0, 0, 500, 400);
            g.TranslateTransform(i == 0 ? 164 : 226, 0);
            g.ScaleTransform(2, 2);
            lamp.Draw(g, Scene(i), i == 0 ? 0 : 1, false);
            g.Restore(save);
        }
        board.Save(Path.Combine(folder, "bulb.png"), ImageFormat.Png);
    }
}
