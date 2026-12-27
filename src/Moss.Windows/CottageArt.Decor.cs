using System.Drawing.Drawing2D;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class CottageArt
{
    // Fasten decorations to the actual branch, eave, mast or stone.
    // An outward facing hook keeps the entrance and the pet unobstructed.
    private static PointF Peg(Species pet) => pet switch
    {
        Species.Cat => new(86, -134),
        Species.BlackCat => new(87, -98),
        Species.Dog => new(-89, -108),
        Species.Bean => new(91, -145),
        Species.Rabbit => new(-79, -93),
        Species.Hedgehog => new(82, -107),
        Species.Bear => new(85, -94),
        Species.Fox => new(-81, -108),
        Species.Panda => new(-87, -139),
        Species.Mouse => new(-97, -133),
        Species.Bird => new(82, -112),
        Species.Finch => new(71, -113),
        Species.Duck => new(-84, -103),
        Species.Aviator => new(80, -84),
        Species.Octopus => new(81, -99),
        Species.Penguin => new(-80, -113),
        _ => throw new ArgumentOutOfRangeException(nameof(pet))
    };

    private void Dressing(Species pet)
    {
        if (Decor == HomeDecor.Natural) return;
        PointF peg = Peg(pet);
        int side = Sign(peg.X);
        if (Decor == HomeDecor.Moonlight)
        {
            if (Ambient)
            {
                float light = 1 + .19f * Sin(Time * 2) + Guest.Brush * .45f;
                Star(104 * side, -172, 6 * light, 0xffefaf);
                Star(64 * side, -211, 4 * light, 0xfff5e2);
                Star(-94 * side, -153, 5 * light, 0xfff7d4);
            }
            return;
        }
        if (Decor == HomeDecor.Wildflowers)
        {
            if (Ambient)
            {
                if (!Still && Guest.Brush > 0)
                    for (int i = 0; i < 3; ++i)
                    {
                        float t = Guest.Inside;
                        float x = side * (93 + 16 * Sin(5 * t + i));
                        float y = peg.Y + 47 * t - 24 * Sin(PI * t) - i * 9;
                        Oval(x, y, 5 * Guest.Brush, 3 * Guest.Brush, i == 0 ? Cream : 0xffa9ae);
                    }
                return;
            }
            Fit(.76f, () => Posy(-side * 102, -39, -side, .88f), .1f, 9);
            Fit(.85f, () => Posy(peg.X, peg.Y, side, 1), .12f, 10);
            return;
        }

        float px = peg.X + 22 * side;
        float py = peg.Y - 20;
        if (Ambient)
        {
            int light = (int)(93 + 78 * Guest.Warmth + 17 * Sin(2.4f * Time));
            Glow(px, py + 32, 22, 27, 0xffdd6b, light);
            Glow(px - side * 19, py + 51, 28, 20, 0xffac38, light / 2);
            return;
        }
        Fit(.81f, () =>
        {
            for (int i = 0; i < 2; ++i)
                g.DrawBezier(Stroke(i == 0 ? Ink : Brass, i == 0 ? 7 : 3), peg.X, peg.Y,
                    peg.X + side * 6, py - 7, px, py - 13, px, py);
            Cabochon(peg.X, peg.Y, 6, 6, Cream, Honey, Ink, 2);
            Line(Ink, 3, px, py, px, py + 14);
        }, .08f, 11);
        Fit(.9f, () =>
        {
            Line(Ink, 5, px, py + 43, px, py + 63);
            Line(Honey, 3, px, py + 44, px, py + 62);
            Block(px - 11, py + 11, 22, 42, 6, 0xad3936, Ink, 2.5f);
            Cabochon(px, py + 32, 16, 17, 0xffffa6, 0xed5832, 0x6b292a, 2.5f);
            Oval(px, py + 32, 10, 16, 0xffc548, 0xb54721, 1.5f);
            Oval(px, py + 32, 4, 15, 0xfff1a1);
            Line(Brass, 2, px - 6, py + 13, px + 6, py + 13);
            Line(Brass, 2, px - 6, py + 50, px + 6, py + 50);
        }, .1f, 10);
    }

    private void Posy(float x, float y, int side, float scale)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(side * scale, scale);
        g.DrawBezier(Stroke(Pine, 4), -19, 24, 7, 16, -7, -26, 21, -35);
        Frond(0, 3, 27, -16, 0x90bd42);
        Frond(-4, -9, -15, -25, 0x74a648);
        Frond(-7, 14, 20, 14, 0x588a46);
        Frond(-10, 10, -24, -6, 0x98be42);
        Blossom(13, -27, 12, true);
        Blossom(-16, 12, 12, true);
        Blossom(1, -4, 17, false);
        g.Restore(state);
    }

    private void NightSky(Species pet)
    {
        int side = Sign(Peg(pet).X);
        using var dusk = new GraphicsPath();
        dusk.AddEllipse(-116, -219, 232, 208);
        Wash(dusk, 0x24254d, 0x6695a5, 0x363357, 3);
        for (int i = 0; i < 21; ++i)
        {
            float x = 94 * Sin(5 * i), y = -132 + (31 + i * 2) * Cos(5 * i);
            Oval(x, y, 1.6f, 1.6f, 0xffedaf);
        }
        var state = g.Save();
        g.TranslateTransform(83 * side, -190);
        Glow(0, 0, 42, 42, 0xffdeb5, 98);
        using var moon = new GraphicsPath();
        moon.AddBezier(6, -30, -33, -35, -43, 23, -6, 30);
        moon.AddBezier(-6, 30, 9, 34, 23, 22, 26, 13);
        moon.AddBezier(26, 13, -6, 22, -16, -14, 6, -30);
        Wash(moon, 0xfff6be, 0xffd26d, 0x62445b, 2);
        Star(12, -12, 9, Cream);
        g.Restore(state);
    }
}
