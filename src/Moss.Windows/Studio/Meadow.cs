using System.Drawing.Drawing2D;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

// The studio paints this landscape only on a change of pet or pixel density.
internal static class Meadow
{
    public static void Draw(Graphics g)
    {
        using var sky = new LinearGradientBrush(new Rectangle(0, 0, 324, 221),
            Color.FromArgb(241, 240, 209), Color.FromArgb(255, 220, 161), 90f);
        g.FillRectangle(sky, 0, 0, 324, 220);
        using var haze = new SolidBrush(Color.FromArgb(56, Paper));
        using var light = new SolidBrush(Color.FromArgb(255, 250, 209));
        g.FillEllipse(haze, 203, 39, 113, 113);
        g.FillEllipse(haze, 217, 53, 85, 85);
        g.FillEllipse(light, 228, 64, 63, 63);
        Cloud(g, 8, 96, .9f);
        Cloud(g, 278, 132, .67f);
        Cloud(g, 57, 136, .35f);

        Ridge(g, Color.FromArgb(222, 201, 137), 141, 128, 233, 27, 178);
        Ridge(g, Color.FromArgb(175, 185, 124), 134, 182, 84, 214, 126);
        Ridge(g, Color.FromArgb(135, 164, 105), 175, 128, 219, 186, 142);
        for (int i = 0; i < 16; i++)
        {
            float x = i < 8 ? i * 16 : 324 - (i - 8) * 16;
            float height = 17 + MathF.Abs(x - 162) * .3f + 14 * MathF.Cos(i * 7);
            Fir(g, x, 200 + i % 3 * 5, height, Color.FromArgb(108, 146, 93));
        }
        Fir(g, 12, 224, 130, Color.FromArgb(72, 119, 80));
        Fir(g, 45, 225, 88, Color.FromArgb(85, 131, 82));
        Fir(g, 302, 211, 79, Color.FromArgb(82, 127, 80));
        Fir(g, 326, 211, 124, Color.FromArgb(68, 115, 76));
        Ridge(g, Color.FromArgb(167, 186, 100), 202, 177, 236, 166, 204);
        Ridge(g, Color.FromArgb(216, 220, 131), 241, 213, 175, 216, 235);
        Ridge(g, Color.FromArgb(189, 207, 112), 231, 260, 218, 264, 222);
        Ridge(g, Color.FromArgb(125, 163, 82), 232, 266, 296, 257, 230);
        Ridge(g, Color.FromArgb(75, 121, 69), 252, 244, 326, 237, 267);

        // Frame the ground with wildflowers, leaving a clear area for motion.
        var rng = new Random(37);
        for (int i = 0; i < 92; i++)
        {
            int side = i % 2 == 0 ? -1 : 1;
            float x = side == -1 ? rng.Next(106) : 324 - rng.Next(106);
            float y = 235 + 51 * (1 - MathF.Abs(x - 162) / 162f) + rng.Next(34);
            var color = i % 4 == 0 ? Paper : i % 3 == 0 ? Color.FromArgb(255, 187, 81) : Lime;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, x, y, rng.Next(2, 6), 2.5f);
        }
        Sprig(g, 5, 287, 56, -9, Leaf);
        Sprig(g, 302, 291, 44, 15, Pine);
        Sprig(g, 29, 302, 53, 29, Pine);
        Sprig(g, 295, 314, 55, -35, Leaf);
        Sprig(g, 312, 285, 60, -23, Leaf);
        Ridge(g, Pine, 277, 280, 318, 266, 279);
        Sprig(g, 0, 309, 62, 45, Color.FromArgb(107, 151, 77));
        Sprig(g, 320, 309, 66, -64, Color.FromArgb(107, 151, 77));
        Daisy(g, 29, 250, 7);
        Daisy(g, 57, 279, 5);
        Daisy(g, 303, 262, 8);
        Daisy(g, 276, 271, 4);
    }

    private static void Cloud(Graphics g, float x, float y, float scale)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(scale, scale);
        using var brush = new SolidBrush(Color.FromArgb(255, 247, 213));
        g.FillEllipse(brush, -6, -9, 95, 13);
        g.FillEllipse(brush, 10, -16, 31, 18);
        g.FillEllipse(brush, 28, -24, 40, 25);
        g.Restore(state);
    }

    private static void Ridge(Graphics g, Color color, int a, int b, int c, int d, int e)
    {
        using var brush = new SolidBrush(color);
        using var hill = new GraphicsPath();
        hill.AddBezier(-1, a, 51, b, 122, c, 183, (c + d) * .5f);
        hill.AddBezier(183, (c + d) * .5f, 245, d, 273, e - 5, 325, e);
        hill.AddLine(325, 364, -1, 364);
        g.FillPath(brush, hill);
    }

    private static void Fir(Graphics g, float x, float y, float height, Color color)
    {
        using var brush = new SolidBrush(color);
        for (int i = 0; i < 4; i++)
        {
            float top = y - height * (1 - i * .18f);
            float w = (.09f + i * .041f) * height;
            float b = top + .46f * height;
            g.FillPolygon(brush, new PointF[] { new(x, top), new(x + w, b), new(x - w, b) });
        }
    }

    private static void Sprig(Graphics g, int x, int y, int height, float angle, Color color)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        using var stem = new Pen(color, 2);
        using var leaves = new SolidBrush(color);
        g.DrawLine(stem, 0, 0, 0, -height);
        for (int i = 1; i <= 5; i++)
        {
            g.TranslateTransform(0, -height / 5f);
            float tilt = i == 5 ? 0 : i % 2 == 0 ? 60 : -46;
            g.RotateTransform(tilt);
            g.FillEllipse(leaves, -5, -17, 10, 21);
            g.RotateTransform(-tilt);
        }
        g.Restore(state);
    }

    private static void Daisy(Graphics g, int x, int y, int radius)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(radius / 8f, radius / 8f);
        for (int i = 0; i < 5; i++)
        {
            g.RotateTransform(72);
            g.FillEllipse(Brushes.Ivory, -3, -8, 6, 8);
        }
        g.FillEllipse(Brushes.Goldenrod, -3, -3, 6, 6);
        g.Restore(state);
    }
}
