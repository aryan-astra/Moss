using System.Drawing.Drawing2D;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

// All coordinates are in the studio's 324 × 363 plate. Only Breeze runs per frame.
internal static class Meadow
{
    private readonly record struct Light(int Hour, int Sky, int Haze, int Grass, float Moon);

    private static readonly Light[] Day =
    [
        new(0,  0x788AB6, 0xD9CCDD, 0x94BAA5, 1),
        new(5,  0x899AC4, 0xF0C8BE, 0xA9C094, .85f),
        new(7,  0xF4C49C, 0xFFF2C3, 0xE6DD8C, 0),
        new(10, 0x8BD0EB, 0xFFF5D5, 0xDDE78F, 0),
        new(15, 0x91CFE1, 0xFFF1C6, 0xDFE88B, 0),
        new(18, 0xF5B99C, 0xFFDF95, 0xECD27F, 0),
        new(20, 0x9990BB, 0xF5B9A7, 0xB5C28C, .65f),
        new(22, 0x788AB6, 0xD9CCDD, 0x94BAA5, 1),
        new(24, 0x788AB6, 0xD9CCDD, 0x94BAA5, 1)
    ];

    private static Color Rgb(int rgb) => Color.FromArgb(rgb | unchecked((int)0xFF000000));

    private static Color Mix(Color a, Color b, float t)
    {
        int Channel(int x, int y) => (int)MathF.Round(x + (y - x) * t);
        return Color.FromArgb(Channel(a.R, b.R), Channel(a.G, b.G), Channel(a.B, b.B));
    }

    public static void Draw(Graphics g, Companion pet, int minute)
    {
        float hour = minute / 60f;
        int i = 1;
        while (hour > Day[i].Hour) i++;
        Light a = Day[i - 1], b = Day[i];
        float t = (hour - a.Hour) / (b.Hour - a.Hour);
        var sky = Mix(Rgb(a.Sky), Rgb(b.Sky), t);
        var haze = Mix(Rgb(a.Haze), Rgb(b.Haze), t);
        var grass = Mix(Rgb(a.Grass), Rgb(b.Grass), t);
        float moon = a.Moon + (b.Moon - a.Moon) * t;

        g.Clear(Linen);
        Sky(g, sky, haze, moon, hour);
        var mist = Mix(sky, haze, .6f);
        Ridge(g, Mix(mist, Rgb(0x609CAB), .36f), 156, 128, 146, 127, 157, 138, 150);
        Ridge(g, Mix(mist, Rgb(0x518F85), .53f), 138, 133, 167, 164, 162, 137, 135);
        Ridge(g, Mix(grass, Rgb(0x427D73), .64f), 159, 141, 182, 176, 170, 153, 161);

        var random = new Random(37);
        var wood = Mix(grass, Rgb(0x1E6254), .74f);
        for (int x = -2; x < 332; x += random.Next(4, 12))
        {
            float y = 187 - MathF.Abs(162 - x) * .1f;
            Fir(g, x, y + 8, random.Next(14, 34), Mix(wood, haze, random.Next(8, 30) / 100f));
        }
        Cottage(g, moon);
        Fir(g, 306, 181, 51, wood);
        Fir(g, 319, 182, 62, wood);
        Ridge(g, Mix(grass, wood, .48f), 167, 165, 185, 185, 194, 170, 169);
        Ridge(g, Mix(grass, wood, .24f), 183, 175, 215, 204, 199, 170, 179);
        Fence(g);
        Ridge(g, grass, 213, 201, 197, 210, 225, 204, 207);
        Tree(g, random, wood, grass);

        bool pond = pet.Breed is "frog" or "capybara" ||
            pet.Pet is Species.Octopus or Species.Duck or Species.Penguin or Species.Aviator;
        if (pond) Pond(g, sky);
        Ridge(g, Mix(grass, wood, .22f), 213, 221, 245, 236, 227, 259, 239);
        Ridge(g, grass, 252, 232, 252, 248, 255, 233, 224);

        // Short horizontal marks follow the hillside. Keep the clearing quiet
        // so that even a white coat without its outline has a readable edge.
        using var mark = new Pen(Color.Empty, 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        for (int n = 0; n < 202; n++)
        {
            int x = random.Next(324), y = random.Next(214, 286);
            if (pond && x > 196 && y < 238 || x > 75 && x < 244 && y > 231) continue;
            mark.Color = Color.FromArgb(n % 3 == 0 ? 110 : 48, n % 3 == 0 ? Paper : wood);
            g.DrawLine(mark, x, y, x + random.Next(2, 11), y + random.Next(-1, 2));
        }
        Ridge(g, Mix(wood, grass, .34f), 235, 232, 294, 291, 293, 238, 238);
        Ridge(g, wood, 262, 250, 311, 296, 283, 266, 247);
        Ridge(g, Linen, 297, 318, 290, 294, 296, 318, 296);
        Flowers(g, random, pet, pond, wood, grass);
    }

    private static void Sky(Graphics g, Color sky, Color haze, float moon, float hour)
    {
        using var wash = new LinearGradientBrush(new Rectangle(0, -1, 324, 184), Paper, haze, 90f);
        wash.InterpolationColors = new ColorBlend
        {
            Colors = [Linen, Mix(Paper, sky, .24f), sky, haze],
            Positions = [0, .35f, .55f, 1]
        };
        g.FillRectangle(wash, 0, 0, 324, 181);
        float x = 262 - 12 * MathF.Sin(hour * MathF.PI / 12);
        float y = 103 - 9 * MathF.Cos(hour * MathF.PI / 6);
        using var light = new SolidBrush(Color.FromArgb(42, Paper));
        g.FillEllipse(light, x - 32, y - 32, 64, 64);
        g.FillEllipse(light, x - 25, y - 25, 50, 50);
        light.Color = Mix(Rgb(0xFFF5B4), Paper, moon);
        g.FillEllipse(light, x - 18, y - 18, 36, 36);
        light.Color = Color.FromArgb((int)(moon * 255), Mix(sky, Paper, .23f));
        g.FillEllipse(light, x - 8, y - 19, 29, 29);
        light.Color = Color.FromArgb((int)(moon * 245), Paper);
        foreach (var (sx, sy) in new[] { (73, 92), (96, 111), (226, 78), (301, 87), (210, 106), (288, 118) })
            g.FillPolygon(light, new Point[] { new(sx, sy - 3), new(sx + 2, sy), new(sx, sy + 3), new(sx - 2, sy) });

        light.Color = Color.FromArgb((int)(185 - 115 * moon), Paper);
        Cloud(40, 119, .94f);
        Cloud(182, 131, .68f);
        Cloud(276, 115, .74f);
        void Cloud(float left, float top, float s)
        {
            g.FillEllipse(light, left, top, 76 * s, 5 * s);
            g.FillEllipse(light, left + 11 * s, top - 5 * s, 25 * s, 9 * s);
            g.FillEllipse(light, left + 25 * s, top - 11 * s, 28 * s, 15 * s);
        }
    }

    private static void Ridge(Graphics g, Color color, int a, int b, int c, int d, int e, int f, int h)
    {
        using var brush = new SolidBrush(color);
        using var hill = new GraphicsPath();
        hill.AddBezier(-2, a, 59, b, 104, c, 162, d);
        hill.AddBezier(162, d, 220, e, 267, f, 326, h);
        hill.AddLine(326, 317, -2, 317);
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

    private static void Cottage(Graphics g, float moon)
    {
        using var wall = new SolidBrush(Rgb(0xFFF1C8));
        using var roof = new SolidBrush(Rgb(0xB25D41));
        using var window = new SolidBrush(Mix(Rgb(0x5C6153), Rgb(0xFFBB46), moon));
        g.FillRectangle(roof, 281, 143, 3, 9);
        g.FillPolygon(wall, new Point[] { new(256, 157), new(265, 147), new(291, 157), new(291, 181), new(256, 181) });
        g.FillPolygon(roof, new Point[] { new(264, 146), new(286, 146), new(294, 158), new(273, 158) });
        using var edge = new Pen(roof, 2);
        g.DrawLine(edge, 254, 158, 265, 147);
        g.FillRectangle(window, 262, 160, 6, 13);
        g.FillRectangle(window, 276, 160, 4, 5);
        g.FillRectangle(window, 284, 160, 4, 5);
    }

    private static void Fence(Graphics g)
    {
        using var rail = new Pen(Rgb(0x927A4F), 2);
        g.DrawLine(rail, 217, 192, 328, 182);
        g.DrawLine(rail, 217, 197, 328, 187);
        for (int x = 220; x < 330; x += 19)
        {
            float y = 188 - (x - 220) * .09f;
            g.DrawLine(rail, x, y, x + 1, y + 14);
        }
    }

    private static void Tree(Graphics g, Random random, Color wood, Color grass)
    {
        using var trunk = new Pen(Rgb(0x655940), 17);
        g.DrawBezier(trunk, 0, 238, 17, 197, -8, 151, 11, 106);
        trunk.Width = 6;
        g.DrawBezier(trunk, 1, 182, 10, 131, 38, 161, 53, 111);
        trunk.Width = 2;
        g.DrawLine(trunk, 29, 148, 21, 118);
        g.DrawLine(trunk, 41, 137, 66, 129);
        using var leaf = new SolidBrush(wood);
        foreach (var (x, y, r) in new[] { (9, 117, 36), (41, 112, 23), (61, 123, 14), (2, 85, 28) })
        {
            leaf.Color = wood;
            g.FillEllipse(leaf, x - r, y - r, 2 * r, 2 * r);
            for (int i = 0; i < 55; i++)
            {
                float angle = random.NextSingle() * MathF.Tau;
                float spread = r * MathF.Sqrt(random.NextSingle());
                float dx = spread * MathF.Cos(angle), dy = spread * MathF.Sin(angle);
                float sun = .26f + .19f * (dx - dy) / r + random.NextSingle() * .23f;
                leaf.Color = Mix(wood, grass, sun);
                g.FillEllipse(leaf, x + dx - 7, y + dy - 5, random.Next(9, 18), random.Next(6, 13));
            }
        }
    }

    private static void Pond(Graphics g, Color sky)
    {
        using var water = new SolidBrush(Mix(Rgb(0x4EBFB1), sky, .45f));
        g.FillEllipse(water, 185, 202, 236, 42);
        using var glint = new Pen(Color.FromArgb(164, Paper), 1.6f);
        g.DrawLine(glint, 234, 216, 252, 216);
        g.DrawLine(glint, 252, 220, 265, 220);
        g.DrawLine(glint, 282, 213, 306, 213);
        water.Color = Rgb(0x448960);
        g.FillEllipse(water, 270, 219, 22, 5);
        water.Color = Rgb(0xFFE7D8);
        g.FillEllipse(water, 276, 215, 9, 6);
    }

    private static void Flowers(Graphics g, Random random, Companion pet, bool pond, Color wood, Color grass)
    {
        var green = Mix(wood, grass, .42f);
        using var leaf = new SolidBrush(green);
        using var blade = new GraphicsPath();
        // Tufts get larger towards the lower edge of the page.
        for (int n = 0; n < 116; n++)
        {
            float x = random.Next(110);
            float y = random.Next(249, 298) + .22f * x;
            if (y > 301) continue;
            float length = random.Next(7, 34) * (1 - .006f * x);
            if ((n & 1) == 0) x = 324 - x;
            float dx = random.Next(-17, 18);
            leaf.Color = n % 3 == 0 ? wood : n % 3 == 1 ? green : Mix(grass, wood, .25f);
            blade.Reset();
            blade.AddBezier(x, y, x - 2, y - 7, x + dx * .4f, y - length, x + dx, y - length);
            blade.AddBezier(x + dx, y - length, x + dx * .6f, y - length + 2, x + 5, y - 5, x, y);
            g.FillPath(leaf, blade);
        }

        using var stem = new Pen(wood, 1.8f);
        if (pond)
        {
            stem.Width = 2.4f;
            leaf.Color = Rgb(0x98573C);
            for (int n = 0; n < 3; n++)
            {
                int x = 296 + n * 10, y = 219 - n % 2 * 16;
                g.DrawLine(stem, x, 262, x - 3, y);
                g.FillEllipse(leaf, x - 6, y - 10, 6, 17);
            }
        }
        else if (pet.Pet == Species.Panda)
        {
            stem.Width = 4;
            leaf.Color = wood;
            for (int n = 0; n < 4; n++)
            {
                int y = 215 + n * 17;
                g.DrawLine(stem, 306, y, 306, y + 14);
                g.FillEllipse(leaf, n % 2 == 0 ? 279 : 306, y, 27, 6);
            }
        }
        else if (pet.Pet is Species.Bean or Species.Hedgehog or Species.Fox)
        {
            leaf.Color = Rgb(0xBE5A3B);
            g.FillRectangle(Brushes.Ivory, 293, 247, 7, 19);
            g.FillPie(leaf, 280, 235, 33, 29, 180, 180);
            g.FillEllipse(Brushes.Ivory, 291, 239, 5, 4);
            g.FillEllipse(Brushes.Ivory, 302, 243, 4, 3);
        }
        stem.Width = 1.4f;
        using var pollen = new SolidBrush(Rgb(0xE7A42E));
        using var petals = new SolidBrush(Paper);
        foreach (var (x, y, r) in new[] { (17, 242, 9), (36, 258, 6), (60, 280, 5), (268, 271, 5), (308, 276, 8), (289, 286, 5) })
        {
            g.DrawBezier(stem, x, y, x, y + 9, x + 7, y + 10, x + 6, y + 17);
            for (int n = 0; n < 7; n++)
            {
                float theta = n * MathF.Tau / 7;
                float dx = MathF.Cos(theta) * .62f, dy = MathF.Sin(theta) * .62f;
                g.FillEllipse(petals, x + r * (dx - .39f), y + r * (dy - .39f), r * .78f, r * .78f);
            }
            g.FillEllipse(pollen, x - r * .42f, y - r * .42f, r * .84f, r * .84f);
        }
    }

    public static void Breeze(Graphics g, double seconds)
    {
        // Every stem stays rooted. Only the tips follow the passing gust.
        using var stalk = new Pen(Rgb(0x547943), 1.2f);
        using var seed = new Pen(Rgb(0xD59B43), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float wind = (float)(Math.Sin(seconds * 1.3) + .35 * Math.Sin(seconds * 2.7));
        for (int i = 0; i < 8; i++)
        {
            int side = i < 4 ? 1 : -1;
            int j = i % 4;
            float x = side > 0 ? 7 + j * 16 : 319 - j * 17;
            float y = 266 + 6 * j;
            float sway = wind * 2 + (float)Math.Sin(seconds * 1.9 + i);
            float tip = x + sway + side * (j % 2 == 0 ? 2 : -9);
            float top = y - 35 + (i * 7 % 17);
            g.DrawBezier(stalk, x, y, x, y - 16, tip, top + 8, tip, top);
            g.DrawLine(seed, tip, top, tip + (tip - x) * .18f, top - 6);
        }
    }
}
