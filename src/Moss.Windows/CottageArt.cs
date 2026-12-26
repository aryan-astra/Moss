using System.Drawing.Drawing2D;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

// The step is (0,0), in the same model units as the animal. The occupied
// cottage reuses a painted still, so only the moving details cost work at rest.
internal sealed class CottageArt(Graphics g) : IDisposable
{
    private const int Ink = 0x442633, Oak = 0x81402d, Honey = 0xe89549, Cream = 0xffedbe;
    private readonly SolidBrush brush = new(Color.Black);
    private readonly Pen pen = new(Color.Black)
    {
        LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round
    };

    internal static void Build(Bitmap target, Species pet, float progress, bool reducedMotion)
    {
        using var graphics = Graphics.FromImage(target);
        graphics.Clear(Color.Transparent);
        using var art = new CottageArt(graphics);
        art.SetView(target);
        art.Assemble(pet, progress, reducedMotion);
    }

    internal static void Occupy(Bitmap target, Bitmap house, float time, bool reducedMotion)
    {
        using var graphics = Graphics.FromImage(target);
        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.DrawImageUnscaled(house, 0, 0);
        graphics.CompositingMode = CompositingMode.SourceOver;
        using var art = new CottageArt(graphics);
        art.SetView(target);
        art.Hearth(reducedMotion ? 0 : time, reducedMotion);
    }

    private void SetView(Bitmap target)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(target.Width / 288f, target.Height / 264f);
        g.TranslateTransform(144, 244);
    }

    private void Assemble(Species species, float progress, bool still)
    {
        var roof = Tiles.For(species);
        Oval(0, -1, 132, 16, 0x281624, alpha: 34);
        Oval(0, -2, 114, 11, 0x281624, alpha: 69);

        // A piece drops past the joint, rebounds slightly and settles. The
        // whole animation can be sought by progress without simulating a timer.
        void Fit(float start, Action paint, float duration = .05f, float height = 18, float slide = 0)
        {
            if (progress < start) return;
            float t = Min(1, (progress - start) / duration);
            if (still || t == 1) { paint(); return; }
            float swing = (1 - t) * (1 - t) * Cos(t * 4.8f);
            var saved = g.Save();
            g.TranslateTransform(swing * slide, -height * swing);
            paint();
            g.Restore(saved);
        }

        // Stones, pegged timber frame, then individual lengths of cedar.
        for (int i = 0; i < 7; i++)
        {
            int j = (i * 3 + 3) % 7;
            Fit(i * .012f, () => Stone((j - 3) * 29, j), .04f, 11);
        }
        Fit(.085f, () => Beam(-99, -19, 198, 11), .05f, 20);
        for (int i = 0; i < 4; i++)
        {
            int x = (i % 2 == 0 ? -1 : 1) * (i < 2 ? 92 : 51);
            Fit(.11f + i * .023f, () => Post(x), .06f, 30, x * .24f);
        }
        Fit(.19f, () => Beam(-101, -100, 202, 13), .06f, 30);
        for (int i = 0; i < 7; i++)
            Fit(.225f + .025f * i, () => Plank(i), .052f, 15, (i % 2 == 0 ? -25 : 25));
        Fit(.39f, Gable, .075f, 36);
        Fit(.435f, Entrance, .08f, 25);
        for (int side = -1; side <= 1; side += 2)
            Fit(side < 0 ? .495f : .535f, () => Window(73 * side), .06f, 18, 23 * side);
        Fit(.56f, Chimney, .07f, 24);
        Fit(.585f, () => Eaves(roof), .075f, 28);
        for (int row = 0; row < 3; row++)
            Fit(.635f + row * .045f, () => Shingles(roof, row), .07f, 20);
        Fit(.77f, () => Badge(species, roof), .06f, 27);
        Fit(.82f, () => Step(roof), .06f, 14);
        for (int side = -1; side <= 1; side += 2)
            Fit(side < 0 ? .855f : .895f, () => Plant(side, roof), .065f, 12, side * 7);
        Fit(.945f, () =>
        {
            Line(Ink, 4, 0, -200, 0, -230);
            Line(Honey, 1.6f, 0, -200, 0, -230);
            Oval(0, -231, 4, 4, 0xffc957, Ink, 2);
        }, .05f, 5);

        if (!still && progress < 1) Sawdust(progress);
    }

    private void Stone(float x, int index)
    {
        Block(x - 15, -13, 31, 15, 5, index % 2 == 0 ? 0xa17870 : 0xbf8c72, Ink, 2.5f);
        Line(0xf1be88, 2, x - 10, -8, x, -8);
        Line(0x7e504b, 1.5f, x + 7, -3, x + 11, -4);
    }

    private void Beam(float x, float y, float width, float height)
    {
        Block(x, y, width, height, 3, Oak, Ink, 3);
        Line(Honey, 2.2f, x + 3, y + 3, x + width - 4, y + 3);
        for (int i = 0; i < 2; i++)
            Oval(x + (i == 0 ? 6 : width - 6), y + height * .58f, 2, 2, 0xffcf7b, Ink, 1.5f);
    }

    private void Post(float x)
    {
        Block(x - 6, -95, 12, 83, 3, 0xa85b36, Ink, 3);
        Line(0xef9c54, 2.8f, x - 3, -91, x - 3, -18);
        Line(0x703325, 1.8f, x + 2, -86, x + 2, -60);
        Oval(x + 1, -25, 2, 3, 0xffc878, Ink, 1.7f);
    }

    private void Plank(int index)
    {
        float y = -29 - 11.2f * index;
        Block(-86, y, 172, 13.5f, 2, index % 2 == 0 ? 0xf2ac61 : 0xf9be77, 0xb8693d, 1.7f);
        Line(0xffdc92, 2.1f, -84, y + 3, 84, y + 3);
        for (int i = 0; i < 4; ++i)
        {
            int x = -81 + i * 40 + index * 13 % 17;
            g.DrawBezier(Stroke(0xcd733c, 1.1f, 165), x, y + 9, x + 6, y + 6, x + 12, y + 11, x + 21, y + 7);
        }
    }

    private void Gable()
    {
        using var peak = new GraphicsPath();
        peak.AddPolygon([new PointF(-98, -92), new(0, -181), new(98, -92)]);
        Paint(peak, 0xffdd97, Oak, 4);
        for (int j = -3; j <= 3; j++)
        {
            float x = 18 * j;
            Line(0xd49460, 1.8f, x, -165 + Abs(x) * .86f, x, -95);
            Line(0xfff3cf, 2, x + 2, -161 + Abs(x) * .86f, x + 2, -100);
        }
        Beam(-101, -101, 202, 11);
        for (int side = -1; side <= 1; side += 2)
        {
            Line(Ink, 10, 92 * side, -72, 71 * side, -94);
            Line(Oak, 6, 92 * side, -72, 71 * side, -94);
        }
    }

    private void Entrance()
    {
        using var arch = new GraphicsPath();
        arch.AddArc(-47, -103, 94, 90, 180, 180);
        arch.AddLine(47, -58, 47, -9);
        arch.AddLine(47, -9, -47, -9);
        arch.CloseFigure();
        g.DrawPath(Stroke(Ink, 20), arch);
        g.DrawPath(Stroke(0xffd186, 14), arch);
        g.DrawPath(Stroke(0xb56637, 9), arch);
        using var shade = new LinearGradientBrush(new PointF(0, -104), new PointF(0, -8),
            Rgb(0x301d31), Rgb(0x8c4837));
        g.FillPath(shade, arch);
        g.DrawPath(Stroke(Ink, 3), arch);
        for (int i = -2; i <= 2; i++)
        {
            float x = i * 17;
            Line(0x321c2a, 1.6f, x, -93 + i * i * 3.8f, x, -15, 110);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Oval(52 * side, -57, 2, 2, Cream, Ink, 1.6f);
            Block(52 * side - 7, -20, 14, 12, 2, Honey, Ink, 2);
        }
    }

    private void Window(float x)
    {
        Block(x - 15, -74, 30, 41, 12, 0x974a34, Ink, 3.3f);
        Block(x - 11, -70, 22, 33, 8, 0xff993f);
        Block(x - 10, -65, 20, 27, 6, 0xffd557);
        Block(x - 9, -53, 18, 14, 4, 0xfff5ad);
        Line(0x71322a, 3.4f, x, -71, x, -35);
        Line(0x71322a, 3.4f, x - 12, -55, x + 12, -55);
        Line(Cream, 2, x - 7, -59, x - 4, -64);
        Beam(x - 17, -36, 34, 8);
    }

    private void Chimney()
    {
        Block(60, -172, 26, 63, 3, 0xb6503d, Ink, 3.6f);
        Line(0x6b2c2f, 5, 82, -169, 82, -119);
        for (int j = 0; j < 4; ++j)
        {
            float y = -165 + j * 10, x = j % 2 == 0 ? 77 : 68;
            Line(0xffac6e, 1.8f, 62, y, 84, y);
            Line(0xffac6e, 1.8f, x, y, x, y + 10);
        }
        Block(55, -182, 36, 14, 4, 0xdd7147, Ink, 3.5f);
        Line(0xffc273, 2.8f, 59, -178, 86, -178);
    }

    private readonly record struct Tiles(int Light, int Mid, int Shade)
    {
        public static Tiles For(Species pet) => pet switch
        {
            Species.Cat => new(0x89daba, 0x328e82, 0x1e5054),
            Species.Bean => new(0xc7dc68, 0x75a345, 0x31532d),
            Species.Dog => new(0xffae64, 0xcc5933, 0x813231),
            Species.Bird => new(0x9ddef5, 0x449acd, 0x345888),
            Species.Octopus => new(0xcbaffb, 0x9463bf, 0x56366f),
            Species.Rabbit => new(0xffb9a5, 0xdf757a, 0x9b475d),
            Species.Penguin => new(0xa3cbea, 0x5276aa, 0x283e63),
            Species.Duck => new(0x97dfa0, 0x4ea67d, 0x235349),
            Species.Bear => new(0xffdb7a, 0xe48731, 0x924628),
            Species.Fox => new(0xff9f68, 0xd64938, 0x862136),
            Species.Panda => new(0xb1d987, 0x6da464, 0x30493d),
            Species.BlackCat => new(0xa7a4e4, 0x5b538a, 0x393258),
            Species.Aviator => new(0xffb483, 0xdb7343, 0x8d3d28),
            Species.Finch => new(0xffbcd4, 0xe06a9c, 0x902f62),
            Species.Mouse => new(0xddc9b3, 0xbd8764, 0x7c4433),
            Species.Hedgehog => new(0xe5be6e, 0xab7037, 0x653229),
            _ => For(Species.Cat)
        };
    }

    private static PointF Roof(float x, float layer)
    {
        float t = Abs(x) / 120;
        float front = -174 + 140 * t - 57 * t * t;
        float back = -202 + 121 * t * t - 33 * t * t * t;
        return new(x, front + (back - front) * layer / 3);
    }

    private void Eaves(Tiles tile)
    {
        using var eave = new GraphicsPath();
        for (int x = -120; x < 120; x += 10) eave.AddLine(Roof(x, 0), Roof(x + 10, 0));
        var saved = g.Save();
        g.SetClip(new Rectangle(-97, -185, 194, 110));
        g.TranslateTransform(0, 8);
        g.DrawPath(Stroke(0x6c2820, 28, 38), eave);
        g.DrawPath(Stroke(0x6c2820, 20, 55), eave);
        g.Restore(saved);
        g.DrawPath(Stroke(Ink, 22), eave);
        g.DrawPath(Stroke(Oak, 15), eave);
        g.DrawPath(Stroke(0xffbb60, 7), eave);
        g.TranslateTransform(0, -5);
        g.DrawPath(Stroke(tile.Shade, 8), eave);
        g.TranslateTransform(0, 5);
    }

    private void Shingles(Tiles tile, int row)
    {
        using var light = new LinearGradientBrush(new PointF(-121, -152), new PointF(121, -152),
            Rgb(0xffebbc, 38), Rgb(0x271336, 58));
        for (int side = -1; side <= 1; side += 2)
        {
            int count = row == 1 ? 7 : 6;
            for (int j = count - 1; j >= 0; j--)
            {
                float a = j * 120f / count, b = (j + 1) * 120f / count;
                var left = Roof(a * side, row);
                var right = Roof(b * side, row);
                var upper = Roof(a * side, row + 1);
                var outer = Roof(b * side, row + 1);
                using var path = new GraphicsPath();
                path.AddBezier(left, new(left.X + 3 * side, left.Y + 9),
                    new(right.X - 2 * side, right.Y + 7), right);
                path.AddLine(right, outer);
                path.AddLine(outer, upper);
                path.CloseFigure();
                Paint(path, (j + row) % 3 == 0 ? tile.Light : tile.Mid, tile.Shade, 2.7f);
                g.FillPath(light, path);
                Line(0xfff7be, 2.5f, upper.X + 4 * side, upper.Y + 5,
                    outer.X - 6 * side, outer.Y + 4, 125);
                if ((j + row) % 2 == 0)
                    Oval(left.X + 5 * side, left.Y + 1, 1.6f, 1.2f, Cream, alpha: 136);
            }
        }
    }

    private void Badge(Species pet, Tiles tile)
    {
        var sp = g.Save();
        g.TranslateTransform(0, -132);
        Oval(0, 2, 20, 20, Oak, Ink, 3);
        Oval(0, 0, 18, 18, 0xffcf73, Ink, 2);
        Oval(0, 0, 14, 14, tile.Shade);
        const int gold = 0xffe499;
        switch (pet)
        {
            case Species.Cat or Species.Penguin:
                Oval(-2, 0, 8, 5.7f, gold);
                g.FillPolygon(Fill(gold), [new PointF(3, 0), new(10, -6), new(10, 6)]);
                Oval(-5, -1, 1.5f, 1.5f, tile.Shade);
                break;
            case Species.Bird or Species.Duck or Species.Finch:
                Line(gold, 2.5f, 1, 4, 1, -8);
                Line(gold, 3.5f, 1, -8, 7, -5);
                Oval(-3, 5, 5, 4, gold);
                break;
            case Species.Bean or Species.Panda or Species.Hedgehog:
                Leaf(-7, 7, 8, -8, 8, gold);
                Line(tile.Shade, 1.6f, -7, 7, 2, -2);
                break;
            case Species.Octopus or Species.Aviator:
                for (int i = 0; i < 5; ++i)
                {
                    Line(gold, 4, 0, 0, 0, -8);
                    g.RotateTransform(72);
                }
                break;
            case Species.BlackCat:
                Oval(-1, 0, 9, 9, gold);
                Oval(3, -3, 8, 8, tile.Shade);
                Oval(6, -3, 2, 2, Cream);
                break;
            case Species.Mouse:
                Oval(-6, -3, 4, 4, gold);
                Oval(6, -3, 4, 4, gold);
                Oval(0, 3, 6, 6, gold);
                break;
            case Species.Rabbit:
                Oval(-4, -5, 2.8f, 6, gold);
                Oval(4, -5, 2.8f, 6, gold);
                Oval(0, 4, 7, 5, gold);
                break;
            default:
                Oval(0, 4, 6, 4.5f, gold);
                for (int i = -1; i <= 1; i++) Oval(i * 6, -6 + 2 * i * i, 2.65f, 3.4f, gold);
                break;
        }
        g.Restore(sp);
    }

    private void Step(Tiles tile)
    {
        Block(-58, -12, 116, 15, 5, 0xbc6e43, Ink, 3);
        Line(0xffcd7f, 3, -54, -8, 54, -8);
        Oval(0, -4, 50, 10, tile.Mid, Ink, 2.5f);
        Oval(0, -4, 42, 6.5f, tile.Shade, tile.Light, 2);
    }

    private void Leaf(float x, float y, float toX, float toY, float size, int color)
    {
        float length = Sqrt((toX - x) * (toX - x) + (toY - y) * (toY - y));
        float dx = (toY - y) * size / length, dy = (x - toX) * size / length;
        using var leaf = new GraphicsPath();
        leaf.AddBezier(x, y, x + dx, y + dy, toX + dx, toY + dy, toX, toY);
        leaf.AddBezier(toX, toY, toX - dx, toY - dy, x - dx, y - dy, x, y);
        Paint(leaf, color);
    }

    private void Plant(int side, Tiles tile)
    {
        var saved = g.Save();
        g.ScaleTransform(side, 1);
        Oval(101, -6, 31, 9, 0x3d5733, Ink, 2);
        for (int i = 0; i < 6; ++i)
        {
            float end = 76 + i * 11;
            float top = -22 - 21 * Sin(i * .64f);
            Leaf(105, -6, end, top, 10.5f, 0x32492e);
            Leaf(105, -6, end, top + 2, 8, i % 2 == 1 ? 0x96b649 : 0x56904a);
            Line(0xc1d35a, 1.6f, 104, -7, (end + 105) / 2, top * .65f);
        }
        for (int i = 0; i < 3; ++i)
        {
            float x = 69 + i * 13, y = i == 1 ? -22 : -16;
            Oval(x, y + 4, 10, 8, 0x59772b);
            int color = i == 1 ? tile.Light : side < 0 ? 0xff8662 : 0xffcf50;
            for (int j = 0; j < 5; j++)
                Oval(x + 4 * Sin(j * Tau / 5), y + 4 * Cos(j * Tau / 5), 3.7f, 3.7f, color);
            Oval(x, y, 3, 3, Cream);
        }
        Block(60, -11, 41, 14, 4, 0xc26144, Ink, 2.5f);
        Line(0xffb562, 3, 62, -8, 98, -8);
        Line(0x87372e, 2.5f, 65, -1, 96, -1);
        for (int x = 67; x <= 93; x += 13) Oval(x, -5, 1.4f, 1.4f, Cream, alpha: 180);
        Oval(117, -15, 4.5f, 11, Cream, Ink, 2);
        Oval(117, -23, 12, 7.5f, 0xe44b3c, Ink, 2.5f);
        Oval(112, -24, 2.8f, 2.8f, Cream);
        Oval(121, -22, 2.3f, 2.3f, Cream);
        g.Restore(saved);
    }

    private void Sawdust(float progress)
    {
        float tick = progress * 20, phase = tick - Floor(tick);
        if (phase > .8f || tick < 1) return;
        int side = (int)tick % 2 == 0 ? 1 : -1;
        float x = side * (progress < .15f ? 74 : 97);
        float y = -9 - Min(1, Max(0, progress - .13f) * 2) * 88;
        if (progress > .77f) { x = 45 * side; y = progress > .82f ? -12 : -130; }
        for (int i = 0; i < 5; i++)
        {
            float a = i * 1.3f, dx = Cos(a) * phase * 26, dy = phase * (35 * phase - 42 + 18 * Sin(a));
            Line(i % 2 == 0 ? Cream : 0xffad40, 3, x + dx, y + dy, x + dx + 4 * Cos(a), y + dy + 5 * Sin(a),
                (int)(250 * (1 - phase)));
        }
    }

    private void Hearth(float time, bool still)
    {
        // Ember glints, a cloth pennant and soft puffs blown toward the right.
        for (int x = -73; x <= 73; x += 146)
        {
            float warmth = .75f + .14f * Sin(3 * time + x) + .11f * Sin(6 * time);
            for (int i = 1; i <= 4; ++i)
                Oval(x, -52, 6 + 5 * i, 9 + 5 * i, 0xffcd56, alpha: (int)(24 * warmth));
        }
        float wave = 3 * Sin(time * 3);
        using var flag = new GraphicsPath();
        flag.AddBezier(-1, -227, -17, -233 + wave, -21, -219, -40, -225 - wave);
        flag.AddLine(-40, -225 - wave, -31, -215 - wave);
        flag.AddLine(-31, -215 - wave, -40, -209 - wave);
        flag.AddBezier(-40, -209 - wave, -24, -203, -17, -218 + wave, -1, -210);
        flag.CloseFigure();
        Paint(flag, 0xeb5949, Ink, 2.5f);
        Line(0xffbe55, 2.8f, -6, -225, -6, -213);
        Oval(-16, -218 + wave * .5f, 3.8f, 3.8f, Cream);
        if (still) return;
        for (int j = 0; j < 4; j++)
        {
            float t = time * .35f + j * .25f;
            t -= Floor(t);
            float x = 73 + t * t * 26 + 5 * Sin(10 * t + time), y = -183 - t * 44;
            float radius = 2 + 11 * t;
            int opacity = (int)(48 * Sin(t * PI));
            for (int i = 0; i < 4; i++)
            {
                float r = radius * (1.25f - i * .18f);
                Oval(x + i * .7f, y - i * .55f, r, r, 0xfff3de, alpha: opacity);
            }
        }
    }

    private static Color Rgb(int rgb, int alpha = 255) => Color.FromArgb((alpha << 24) | rgb);
    private SolidBrush Fill(int rgb, int alpha = 255) { brush.Color = Rgb(rgb, alpha); return brush; }
    private Pen Stroke(int rgb, float width, int alpha = 255)
    {
        pen.Color = Rgb(rgb, alpha);
        pen.Width = width;
        return pen;
    }

    private void Line(int color, float width, float x, float y, float x1, float y1, int alpha = 255) =>
        g.DrawLine(Stroke(color, width, alpha), x, y, x1, y1);

    private void Oval(float x, float y, float rx, float ry, int color, int outline = 0, float width = 0, int alpha = 255)
    {
        var rect = new RectangleF(x - rx, y - ry, rx * 2, ry * 2);
        g.FillEllipse(Fill(color, alpha), rect);
        if (width > 0) g.DrawEllipse(Stroke(outline, width), rect);
    }

    private void Block(float x, float y, float w, float h, float radius, int color, int edge = 0, float width = 0)
    {
        float d = Min(Min(w, h), 2 * radius);
        using var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        Paint(path, color, edge, width);
    }

    private void Paint(GraphicsPath path, int color, int edge = 0, float width = 0)
    {
        g.FillPath(Fill(color), path);
        if (width > 0) g.DrawPath(Stroke(edge, width), path);
    }

    public void Dispose()
    {
        pen.Dispose();
        brush.Dispose();
    }
}
