using System.Drawing.Drawing2D;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class CottageArt
{
    // Leave open air around each silhouette. These surroundings assemble
    // with the home and become part of its stationary rear layer.
    private void Surroundings(Species pet)
    {
        if (Decor == HomeDecor.Moonlight)
            Fit(.06f, () => NightSky(pet), .13f, 6);
        switch (pet)
        {
            case Species.Cat:
                Canopy();
                break;
            case Species.BlackCat:
                Fit(.24f, () =>
                {
                    using var drape = new GraphicsPath();
                    drape.AddBezier(-83, -49, -87, -188, 87, -188, 83, -49);
                    drape.CloseFigure();
                    Wash(drape, 0x373363, 0xb690be, 0x402e4e, 3);
                    for (int i = -2; i <= 2; ++i)
                    {
                        if (i == 0) continue;
                        int x = 27 * i, y = -120 + 12 * Math.Abs(i);
                        Line(0xffcc9d, 1.8f, x, y - 21, x, y);
                        Star(x, y, i % 2 == 0 ? 8 : 5, 0xffe5a6);
                    }
                }, .13f, 9);
                break;
            case Species.Dog or Species.Rabbit:
                for (int side = -1; side <= 1; side += 2)
                    Fit(.12f, () =>
                    {
                        float h = pet == Species.Dog ? 73 : 82;
                        for (int i = 0; i < 2; ++i)
                        {
                            float x = side * (120 - 22 * i), y = -h - 9 * i;
                            Poly(0xffdb90, Oak, 2.6f, new(x - 9, -10), new(x - 9, y + 9), new(x, y),
                                new(x + 9, y + 9), new(x + 9, -9));
                            Line(Cream, 3, x - 5, y + 13, x - 5, -20);
                        }
                        Beam(side < 0 ? -132 : 78, -52, 54, 12);
                        Frond(115 * side, -9, 17 * side, -31, 0x76a83e);
                        Frond(118 * side, -9, -17 * side, -30, 0x4c9838);
                    }, .13f, 10);
                break;
            case Species.Bean or Species.Fox or Species.Bear:
                for (int side = -1; side <= 1; side += 2)
                    Fit(side < 0 ? .15f : .24f, () =>
                    {
                        int h = (pet == Species.Bean ? 92 : pet == Species.Bear ? 151 : 119) + side * 12;
                        Fir(side * 101, h, 24, 0x397062);
                        Fir(side * 118, h * .69f, 16, 0x639049);
                    }, .13f, 13);
                break;
            case Species.Penguin:
                Fit(.24f, () =>
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Poly(0x78cde5, SeaInk, 3, new(96 * side, -18), new(119 * side, -111),
                            new(133 * side, -86), new(122 * side, -19));
                        Poly(Foam, 0, 0, new(119 * side, -107), new(130 * side, -86),
                            new(117 * side, -92), new(101 * side, -33));
                    }
                }, .11f, 13);
                break;
            case Species.Octopus:
                Fit(.14f, () =>
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Frond(s * 87, -23, 29 * s, -133, 0x268e88);
                        Frond(s * 102, -23, 22 * s, -87, 0x37b7aa);
                        Frond(s * 95, -23, -26 * s, -139, 0x62d5ac);
                    }
                }, .14f, 13);
                break;
            case Species.Duck or Species.Aviator:
                if (Decor != HomeDecor.Moonlight)
                    Fit(.17f, () => Sunset(pet == Species.Duck), .14f, 12);
                break;
            case Species.Bird or Species.Finch:
                Fit(.24f, () =>
                {
                    float y = pet == Species.Bird ? -176 : -126;
                    Twig(81, -11, 116, -52, 87, y + 27, 106, y, 9);
                    Frond(103, y + 25, 24, -36, 0x89c448);
                    Frond(104, y + 52, 26, -19, 0x6ba742);
                    Frond(99, y + 80, 26, -7, 0xa2c249);
                    Blossom(103, y + 36, 13, pet == Species.Bird);
                }, .15f, 13);
                break;
            case Species.Mouse or Species.Hedgehog:
                Fit(.22f, () =>
                {
                    bool autumn = pet == Species.Hedgehog;
                    float y = autumn ? -113 : -124;
                    Twig(-88, -12, -113, -71, -87, y + 29, -115, y, 8);
                    for (int i = 0; i < 4; ++i)
                    {
                        float x = -108 + 4 * i;
                        if (autumn) FallLeaf(x, y + i * 15, 7 - i * 13, .67f, i);
                        else Frond(x, y + i * 18, i % 2 == 0 ? -20 : 22, -22, 0x8db639);
                    }
                }, .14f, 13);
                break;
            case Species.Panda:
                if (Decor != HomeDecor.Moonlight)
                    Fit(.12f, () =>
                    {
                        for (int i = 0; i < 3; ++i)
                        {
                            int x = 22 + 22 * i, y = -175 + 11 * i;
                            WaterCurve(Ink, 3, x - 11, y - 6, x - 6, y - 7, x - 2, y - 2, x, y);
                            WaterCurve(Ink, 3, x, y, x + 3, y - 6, x + 8, y - 10, x + 13, y - 9);
                        }
                    }, .15f, 11);
                break;
        }
    }

    private void Fir(float x, float height, float span, int green)
    {
        Line(Oak, 6, x, -13, x, -height + 10);
        for (int j = 0; j < 3; ++j)
        {
            float y = -height * (.54f + .23f * j), w = span * (1 - .12f * j);
            float baseY = y + height * .37f;
            Poly(green, Pine, 2.4f, new(x, y), new(x + w, baseY), new(x, baseY - 5), new(x - w, baseY));
            Line(0xb4d25b, 2, x - w * .63f, baseY - 9, x - 1, y + 8);
        }
    }

    private void Sunset(bool pond)
    {
        float cx = pond ? -9 : 36, cy = pond ? -102 : -121;
        using var disk = new GraphicsPath();
        disk.AddEllipse(cx - 78, cy - 78, 156, 156);
        Wash(disk, 0xffad70, 0xfff1b8, 0xd37e45, 2);
        var state = g.Save();
        g.SetClip(disk);
        Oval(cx + 13, cy - 28, 27, 27, 0xffefac);
        for (int i = 0; i < 4; ++i)
            Line(Cream, 4, cx - 82 + 36 * i, cy - 29 + 9 * i, cx - 52 + 36 * i, cy - 29 + 9 * i);
        for (int i = 0; i < 2; ++i)
            g.DrawBezier(Stroke(i == 0 ? 0xb99367 : 0x7a8d68, 51), cx - 85, cy + i * 28 + 11,
                cx - 29, cy + 19, cx + 19, cy + 94, cx + 81, cy + i * 28 + 8);
        g.Restore(state);
    }

    private void Canopy()
    {
        Fit(.24f, () =>
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Line(Ink, 10, 86 * s, -24, 86 * s, -144);
                Line(Brass, 5, 86 * s, -24, 86 * s, -144);
                using var silk = new GraphicsPath();
                silk.AddBezier(0, -178, 13 * s, -133, 43 * s, -104, 68 * s, -88);
                silk.AddLine(68 * s, -88, 52 * s, -51);
                silk.AddLine(52 * s, -51, 104 * s, -42);
                silk.AddBezier(104 * s, -42, 97 * s, -61, 90 * s, -72, 86 * s, -89);
                silk.AddLine(86 * s, -89, 95 * s, -139);
                silk.CloseFigure();
                Wash(silk, 0xff926a, 0xae2d57);
                WaterCurve(0xffae91, 4, 76 * s, -91, 61 * s, -103, 53 * s, -122, 50 * s, -144);
                Line(Ink, 11, 68 * s, -87, 86 * s, -92);
                Line(Brass, 6, 68 * s, -87, 86 * s, -92);
            }
        }, .14f, 14);
        Fit(.46f, () =>
        {
            using var roof = new GraphicsPath();
            roof.AddBezier(-101, -138, -71, -149, -24, -159, 0, -197);
            roof.AddBezier(0, -197, 24, -159, 71, -149, 101, -138);
            for (int i = 0; i < 5; ++i)
            {
                float x = 101 - i * 40.4f;
                roof.AddBezier(x, -138, x - 4, -111, x - 36, -111, x - 40.4f, -138);
            }
            Wash(roof, 0x177c78, 0x12414f, Ink, 4);
            for (int i = -2; i <= 2; ++i)
            {
                WaterCurve(0x68c4b4, 3, 0, -191, 6 * i, -167, 31 * i, -153, 40 * i, -139);
                Star(i * 40, -128, 7, Brass);
            }
            Line(Brass, 3, -97, -138, 97, -138);
            Cabochon(0, -197, 9, 12, Cream, Honey, Ink, 3);
        }, .15f, 17);
    }
}
