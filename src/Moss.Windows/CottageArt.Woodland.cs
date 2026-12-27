using System.Drawing.Drawing2D;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class CottageArt
{
    // The light is high and to the left. Keeping the hotspot off the centre
    // of the silhouette leaves a broad, softer shadow on the opposite edge.
    private void WoodOval(float x, float y, float rx, float ry, int light, int shade, int edge = 0)
    {
        using var shape = new GraphicsPath();
        shape.AddEllipse(x - rx, y - ry, 2 * rx, 2 * ry);
        using var material = new PathGradientBrush(shape)
        {
            CenterPoint = new(x - rx * .32f, y - ry * .42f),
            CenterColor = Rgb(light),
            SurroundColors = [Rgb(shade)]
        };
        g.FillPath(material, shape);
        if (edge != 0) g.DrawPath(Stroke(edge, 1.7f), shape);
    }

    private void WoodLight(float x, float y, float rx, float ry, int color, int alpha)
    {
        using var shape = new GraphicsPath();
        shape.AddEllipse(x - rx, y - ry, 2 * rx, 2 * ry);
        using var falloff = new PathGradientBrush(shape)
        {
            CenterColor = Rgb(color, alpha),
            SurroundColors = [Rgb(color, 0)]
        };
        g.FillPath(falloff, shape);
    }

    // One continuous concave lip: the low centre crosses the bottom of the
    // animal, then the side returns climb behind its shoulders.
    private void WoodRim(float w, float rise, float centre, int highlight, int middle, int shade)
    {
        float bend = (rise - 4 * centre) / 3;
        using var top = new GraphicsPath();
        top.AddBezier(-w, -rise, -.76f * w, bend, .76f * w, bend, w, -rise);
        g.DrawPath(Stroke(0x2c101c, 14, 40), top);
        g.DrawPath(Stroke(0x2c101c, 8, 90), top);
        using var face = (GraphicsPath)top.Clone();
        face.AddBezier(w, -rise, w + 2, 2, w * .58f, 9, 0, 9);
        face.AddBezier(0, 9, -w * .58f, 9, -w - 2, 2, -w, -rise);
        Wash(face, middle, shade, 0x49251e, 2);
        g.DrawPath(Stroke(shade, 9), top);
        g.DrawPath(Stroke(middle, 7), top);
        g.DrawPath(Stroke(highlight, 3), top);
        WoodLight(-.28f * w, -7, w * .6f, 12, highlight, 121);
    }

    private void WoodlandFront(Species pet)
    {
        switch (pet)
        {
            case Species.Rabbit:
                WoodRim(70, 35, 12, 0xffde86, 0xd49243, 0x704120);
                // The furrow has a rolled earthen edge fringed by tufts of sod.
                for (int j = -5; j <= 5; j++)
                {
                    float x = j * 12, y = 2 - j * j * .39f + 1.5f * Sin(j * 2.5f);
                    WoodOval(x, y, 12, 6 + j % 2, j % 3 == 0 ? 0x98be37 : 0xccdb58, 0x416229);
                    Line(0xe9e77d, 1.6f, x - 3, y - 1, x - 6, y - 4);
                    Leaf(x, y, x + 5, y - 9 + j % 3, 2.1f, 0xb7d242);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    Leaf(48 * side, -3, 55 * side, -33, 9, 0x4c912c);
                    Leaf(55 * side, -5, 79 * side, -18, 10, 0x84a92f);
                    WoodBloom(50 * side, -18, 6, 0xffffdd);
                    WoodBloom(68 * side, -12, 5, 0xffbd96);
                }
                break;
            case Species.Bear:
                WoodRim(89, 36, 10, 0xffdb89, 0xbb772f, 0x643822);
                for (int i = -4; i <= 4; i++)
                {
                    float x = i * 21 + 3 * Sin(4 * i), y = -1 - i * i;
                    float h = 9 + .54f * i * i + 1.5f * Sin(i * 5);
                    WoodOval(x, y, 16 + 3 * Cos(i * 3), h, i % 3 == 0 ? 0xada8ad : 0xddd0b5, 0x433a49, 0x302b35);
                    Line(0xffdea7, 2.2f, x - 9, y - .6f * h, x - 3, y - .78f * h);
                    if (Abs(i) >= 2) WoodOval(x + 7, y + 7, 10, 6, 0x9fbb54, 0x395135);
                    if (i == 2 || i == -3) WoodBloom(x + 12, y - 2, 5, Cream);
                }
                break;
            case Species.Fox:
                WoodRim(75, 38, 12, 0xffbd63, 0xb7642a, 0x562122);
                for (int side = -1; side <= 1; side += 2)
                {
                    using var root = new GraphicsPath();
                    root.AddBezier(96 * side, -44, 66 * side, -4, 48 * side, 0, 10 * side, 2);
                    g.DrawPath(Stroke(0x4d2422, 15), root);
                    g.DrawPath(Stroke(0x9a4621, 11), root);
                    g.DrawBezier(Stroke(0xe78938, 3), 96 * side, -48, 66 * side, -8, 48 * side, -4, 10 * side, -2);
                    for (int i = 0; i < 4; i++)
                        WoodOval(side * (58 + 7 * i), -14 - 6 * i, 11, 8, 0xc4bd39, 0x405128);
                    Leaf(41 * side, -7, 60 * side, -30, 7, 0xd58924);
                    Line(0xffbd63, 1.7f, 43 * side, -9, 53 * side, -23);
                }
                WoodOval(3, 0, 11, 6, 0xcc772c, 0x662519);
                WoodOval(2, -1, 7, 4, 0xf89637, 0x672416);
                break;
            case Species.Panda:
                WoodRim(68, 31, 11, 0xffdc76, 0xde4730, 0x6e1421);
                for (int j = -3; j <= 3; j++)
                {
                    float x = j * 16, y = 1 - .52f * j * j;
                    Star(x, y, 3.6f, 0xffbc64);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    WoodOval(65 * side, -17, 14, 21, 0xff7750, 0x8d1620, 0x77271e);
                    WoodOval(66 * side, -19, 8, 9, 0xffe68d, 0xc26921);
                    WoodOval(67 * side, -18, 4, 5, 0xff9633, 0xb23516);
                    Leaf(76 * side, -8, 86 * side, -47, 7, 0x74ab49);
                    Leaf(76 * side, -8, 102 * side, -31, 7, 0x226842);
                }
                break;
            case Species.Hedgehog:
                WoodRim(75, 40, 12, 0xffcd66, 0xcb702c, 0x672b24);
                for (int j = -7; j <= 7; j++)
                {
                    float x = 10 * j, y = 3 - .37f * j * j;
                    Line(0x61291d, 6, x - 3, y - 10, x + 4, y);
                    Line(0xe38c3d, 4, x - 5, y - 10, x + 2, y);
                    Line(0xffbd54, 2, x - 5, y - 10, x, y - 4);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    FallLeaf(43 * side, -6, 28 * side, .9f, 1);
                    FallLeaf(31 * side, 0, 61 * side, .82f, 0);
                    WoodOval(60 * side, -9, 6, 6, 0xff943b, 0xb82123);
                }
                break;
        }
    }

    private void Woodland(Species pet)
    {
        switch (pet)
        {
            case Species.Rabbit: Burrow(); break;
            case Species.Bear: AlpineCave(); break;
            case Species.Fox: RootDen(); break;
            case Species.Panda: BambooGrove(); break;
            case Species.Hedgehog: AutumnNest(); break;
        }
    }

    private void WoodBloom(float x, float y, float r, int color)
    {
        WoodLight(x + 3, y + 4, r * 1.5f, r * 1.4f, 0x3b1918, 170);
        for (int i = 0; i < 5; i++)
            Oval(x + r * .63f * Sin(Tau * i / 5), y - r * .63f * Cos(Tau * i / 5), r * .48f, r * .48f, color);
        WoodOval(x, y, r * .43f, r * .43f, 0xffef79, 0xdc731a);
    }

    // A pressed hollow in the hay. Only the outer curls catch the light.
    private void WoodBed(float w, int highlight, int straw)
    {
        WoodLight(0, -17, w + 19, 27, 0x200f1b, 221);
        WoodOval(0, -22, w, 22, highlight, 0x6d321d, 0x482622);
        WoodOval(0, -23, w - 5, 16, 0x8d4423, straw);
        WoodLight(1, -18, w - 7, 18, 0x441d1b, 212);
        for (int j = 0; j < 23; j++)
        {
            float a = PI * j / 22;
            float x = (w - 7) * Cos(a), y = -24 - 16 * Sin(a);
            Line(j % 3 == 0 ? highlight : straw, 2.2f, x, y, x + 4 * Sin(j * 5), y - 2 - j % 6);
        }
    }

    private void Burrow()
    {
        if (Ambient)
        {
            // Part the clover from its stem rather than sliding the leaves.
            for (int s = -1; s <= 1; s += 2)
            {
                float u = s * (39 + 17 * Guest.Inside + 4 * Guest.Brush);
                float v = -54 + 8 * Guest.Inside;
                Line(Pine, 3, s * 57, -27, u, v);
                for (int i = -1; i <= 1; ++i)
                    Oval(u + i * 7, v - (i == 0 ? 7 : 0), 6, 6, 0x92c753, Pine, 1.6f);
                Oval(u, v, 2, 2, Cream);
            }
            float x = 39 + 34 * Sin(Time * 1.3f), y = -178 + 9 * Cos(3 * Time);
            float wing = 8 + 4 * Sin(12 * Time);
            for (int side = -1; side <= 1; side += 2)
            {
                Oval(x + side * wing, y - 5, wing, 10, 0xff8cac, 0x742e54, 2);
                Oval(x + side * wing * .83f, y + 4, wing * .82f, 6, 0xffb4bc, 0x742e54, 1.6f);
                Oval(x + side * wing * 1.25f, y - 9, 2, 2, Cream);
            }
            Line(Ink, 4, x, y - 6, x, y + 6);
            return;
        }
        Fit(0, () => Oval(0, -9, 122, 16, 0x6b9744, 0x36422b, 3));
        Fit(.07f, () =>
        {
            using var hill = new GraphicsPath();
            hill.AddBezier(-119, -12, -114, -172, 106, -190, 120, -14);
            hill.AddBezier(120, -14, 105, 5, -102, 5, -119, -12);
            Wash(hill, 0xd99959, 0x794323, 0x542e2a, 2);
            for (int i = 0; i < 24; i++)
            {
                int x = (i % 2 == 0 ? -1 : 1) * (71 + 17 * i % 31);
                Oval(x, -12 - 19 * i % 51, 2 + i % 4, 2, i % 3 == 0 ? 0xe59955 : 0x864436);
            }
        }, .16f, 24);
        Fit(.21f, () =>
        {
            using var cap = new GraphicsPath();
            cap.AddBezier(-121, -50, -85, -182, 69, -187, 120, -66);
            cap.AddBezier(120, -66, 126, -37, 102, -50, 93, -75);
            cap.AddBezier(93, -75, 80, -50, 65, -98, 47, -95);
            cap.AddBezier(47, -95, 14, -118, -52, -100, -62, -82);
            cap.AddBezier(-62, -82, -100, -42, -85, -93, -99, -58);
            cap.AddBezier(-99, -58, -105, -36, -125, -27, -121, -50);
            Wash(cap, 0xcde652, 0x345220, 0x415128, 2);
            g.DrawBezier(Stroke(0xe4ee74, 6, 162), -104, -74, -65, -153, 48, -171, 98, -89);
            for (int j = -4; j <= 4; j++)
            {
                int x = j * 21, y = -125 + j * j * 2;
                Line(0x507f31, 3, x - 5, y - 4, x, y);
                Line(0x507f31, 3, x, y, x + 4, y - 6);
                WoodOval(x + 4, y - 8, 7, 4, 0xe9f769, 0x7da831);
                WoodOval(x + 11, y - 6, 3, 3, 0xb4d13b, 0x507622);
            }
        }, .11f);
        Fit(.33f, () =>
        {
            WoodOval(0, -59, 71, 63, 0xffce69, 0x6f3921, 0x56291c);
            g.DrawArc(Stroke(0xffcd75, 4), -67, -119, 134, 121, 169, 146);
            WoodOval(0, -58, 60, 53, 0x422431, 0x200e1b, 0x67301d);
            for (int i = 0; i < 12; i++)
            {
                float a = Tau * i / 12;
                Line(0x673727, 2, 61 * Cos(a), -58 + 53 * Sin(a), 69 * Cos(a), -59 + 62 * Sin(a));
            }
            // Reflected light from the entrance fades at the back of the tunnel.
            WoodLight(7, -44, 48, 38, 0xe16d24, 157);
            g.DrawArc(Stroke(0x9c4a28, 4, 145), -47, -99, 97, 105, 188, 138);
            g.DrawArc(Stroke(0x9c4a28, 3, 93), -37, -88, 72, 76, 191, 124);
            WoodBed(56, 0xffde7b, 0xd88638);
        }, .1f);
        for (int i = 0; i < 3; i++)
            Fit(.43f + i * .065f, () =>
            {
                var save = g.Save();
                g.TranslateTransform(-71 + 24 * i, -103 - 8 * i);
                g.RotateTransform(-22 + i * 12);
                for (int j = -1; j <= 1; j++)
                    Leaf(0, -33, j * 15, -57 + 7 * Abs(j), 7, j == 0 ? 0x48772a : 0x73aa39);
                using var root = new GraphicsPath();
                root.AddBezier(0, 0, -6, -1, -22, -39, -1, -39);
                root.AddBezier(-1, -39, 24, -39, 5, 0, 0, 0);
                Wash(root, 0xffb836, 0xcc4018, 0x883d22, 1.8f);
                Line(0xffc45b, 3.5f, -5, -31, -3, -18);
                Line(0xc95025, 2, 3, -27, 9, -29);
                g.Restore(save);
            }, .08f, 13);
        for (int i = 0; i < 6; i++)
            Fit(.61f + .055f * i, () =>
            {
                int x = (i % 2 == 0 ? -1 : 1) * (77 + i / 2 * 18), y = -20 - (i * 11 % 17);
                Line(0x366236, 4, x - 5, -4, x, y);
                for (int j = 0; j < 3; j++)
                {
                    float angle = j * Tau / 3;
                    WoodOval(x + 9 * Sin(angle), y - 9 * Cos(angle), 9, 8, 0x8ebe39, 0x206235, 0x264c32);
                    Line(0x92c54e, 3, x + 3 * Sin(angle), y - 3 * Cos(angle), x + 10 * Sin(angle), y - 10 * Cos(angle));
                }
                if (i % 2 == 0) WoodBloom(x + 5, y + 6, 6, 0xfff5cc);
            }, .06f, 10);
        Fit(.91f, () => { WoodBloom(33, -128, 9, Cream); WoodBloom(52, -121, 6, 0xffcbbb); });
    }

    private void AlpineCave()
    {
        if (Ambient)
        {
            float drop = -96 + 70 * Guest.Inside;
            Cabochon(-61, drop, 5 + 2 * Guest.Rest, 7, 0xffef86, 0xf69220, 0xa8511d, 1.5f);
            float x = -89 + 22 * Sin(Time * 1.6f), y = -83 + 17 * Sin(3.1f * Time) - 32 * Guest.Brush;
            Oval(x - 5, y - 9, 5, 6 + 3 * Sin(Time * 14), 0xcaf8ff, Ink, 1.5f);
            Oval(x + 1, y - 8, 4, 6, 0xfff9de, Ink, 1.5f);
            Oval(x, y, 11, 7, 0xffbc1a, Ink, 2.4f);
            Line(Ink, 4, x - 3, y - 6, x - 3, y + 6);
            Oval(x + 6, y - 1, 1.8f, 2, Ink);
            return;
        }
        Fit(0, () => Oval(0, -8, 119, 15, 0x687449, 0x293932, 3));
        Fit(.05f, () =>
        {
            Poly(0x647996, 0x302938, 4, new(-100,-26), new(-90,-136), new(-53,-192),
                new(-31,-162), new(14,-215), new(85,-125), new(99,-23));
            Poly(0xa8c3d1, 0, 0, new(14,-213), new(11,-131), new(-41,-139));
            Poly(0xf1ffff, 0, 0, new(-30,-161), new(14,-212), new(56,-158), new(27,-171),
                new(19,-157), new(3,-183), new(-4,-166), new(-10,-173));
            Poly(0xdbeeff, 0, 0, new(-79,-149), new(-53,-189), new(-31,-158), new(-52,-170), new(-61,-154), new(-67,-160));
        }, .14f, 16);
        Fit(.16f, () =>
        {
            using var cave = new GraphicsPath();
            cave.AddPolygon([new PointF(-93,-11), new(-70,-118), new(-12,-157), new(72,-107), new(94,-7)]);
            Wash(cave, 0x130f1b, 0x704637, 0x3b3347, 4);
            WoodOval(0, -61, 60, 62, 0x3f2b35, 0x1e1322);
            WoodLight(-32, -54, 50, 55, 0xff863e, 124);
            for (int side = -1; side <= 1; side += 2)
                for (int j = 0; j < 4; j++)
                    WoodOval(side * (61 - j * 5), -35 - 20 * j, 13, 17, 0x73473d, 0x2a1d2a);
            WoodBed(70, 0xffc75a, 0xab5835);
        });
        for (int i = 0; i < 7; i++)
            Fit(.24f + i * .055f, () =>
            {
                int side = i % 2 == 0 ? -1 : 1;
                int row = i / 2;
                var save = g.Save();
                g.TranslateTransform(i == 6 ? 0 : side * (94 - row * row * 9), -31 - 40 * row);
                g.RotateTransform(i == 6 ? 5 : side * -row * 10);
                if (i == 6) g.ScaleTransform(1.6f, .89f);
                using var slab = new GraphicsPath();
                slab.AddClosedCurve([new PointF(-34,7), new(-27,-23), new(4,-32), new(29,-18),
                    new(35,17), new(7,28), new(-29,23)], .25f);
                Wash(slab, 0xb5afac, 0x36364d, 0x322c40, 2.2f);
                WoodLight(-8, -7, 26, 22, 0xf8ddba, 92);
                Poly(0x464256, 0, 0, new(-23,21), new(10,14), new(27,-15), new(32,16), new(8,26));
                Line(0xd9dbce, 3, -23, -19, 0, -26);
                Line(0x555166, 2.5f, -11, 4, -21, 11);
                Line(0x464359, 2, 13, -21, 10, -14);
                Line(0x464359, 2, 10, -14, 13, -9);
                if (i == 1 || i == 3 || i == 6)
                    for (int j = 0; j < 4; j++)
                        Oval(-23 + 7 * j, -17 - 2 * j, 5, 3 + j % 2 * 2, j % 2 == 0 ? 0x629349 : 0xa2bf4a);
                g.Restore(save);
            }, .085f, 18);
        Fit(.64f, () =>
        {
            WoodLight(-60, -111, 49, 45, 0xffab29, 155);
            for (int i = 0; i < 7; i++)
            {
                int x = -74 + 13 * (i % 3) - 5 * (i / 3);
                int y = -116 - 11 * (i / 3);
                if (i < 3) Line(0xffaa16, 5, x, y, x, y + 13 + 7 * (i % 2));
                Poly(0xffad17, 0x915123, 2, new(x-7,y-4), new(x,y-8), new(x+7,y-4), new(x+7,y+4), new(x,y+8), new(x-7,y+4));
                Line(0xffeb7a, 2, x - 4, y - 3, x, y - 5);
            }
        });
        for (int i = 0; i < 8; i++)
            Fit(.7f + i * .031f, () =>
            {
                int x = (i % 2 == 0 ? -1 : 1) * (72 + i / 2 * 14), y = -17 - (i * 13 % 21);
                Line(0x38603d, 4, x, -5, x - 4, y);
                Leaf(x, -6, x + 15, y + 5, 7, 0x78a842);
                WoodBloom(x - 4, y, 8, i % 3 == 2 ? 0xff8863 : 0xfffada);
            });
    }

    private void RootDen()
    {
        if (Ambient)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Frond(s * 69, -18, s * (-30 + 21 * Guest.Inside), -38 + 12 * Guest.Brush, 0x739e3b);
                Frond(s * 71, -18, s * (-5 + 19 * Guest.Inside), -28, 0xa8b743);
            }
            for (int i = 0; i < 5; i++)
            {
                float t = Time * 1.45f + i * 2.4f;
                float x = (i % 2 == 0 ? -1 : 1) * (79 + 20 * Sin(t) - 28 * Guest.Inside);
                float y = -44 - 19 * i + 11 * Cos(1.6f * t);
                float r = 2.6f + 1.6f * Sin(2 * t);
                Glow(x, y, r * 4, r * 4, 0xffb52c, 195);
                Oval(x, y, r, r, 0xfff591);
            }
            return;
        }
        Fit(0, () => Oval(0, -8, 112, 16, 0x4b6433, 0x303427, 4));
        Fit(.06f, () =>
        {
            using var earth = new GraphicsPath();
            earth.AddBezier(-101, -10, -78, -107, -68, -138, 62, -140);
            earth.AddBezier(62, -140, 89, -111, 75, -28, 111, -12);
            earth.CloseFigure();
            Wash(earth, 0x73311d, 0xbf7541, 0x682e20, 3);
            using var den = new GraphicsPath();
            den.AddBezier(-56, -8, -67, -117, 50, -166, 63, -9);
            den.CloseFigure();
            g.DrawPath(Stroke(0xd98d42, 12), den);
            Wash(den, 0x1c1017, 0x79371f, 0x381820, 4);
            WoodLight(26, -53, 33, 48, 0xff9334, 160);
            g.DrawBezier(Stroke(0x441719, 5, 149), -36, -37, -35, -98, 30, -118, 48, -22);
            for (int i = 0; i < 8; i++)
                WoodOval((i - 4) * 12, -36 + .8f * (i - 4) * (i - 4), 13, 9, 0xc17229, 0x57281a);
            WoodBed(62, 0xffbd54, 0xbe5c23);
        }, .13f);

        // A fallen trunk spans the opening. Its branching roots clasp the bank.
        Fit(.19f, () =>
        {
            Line(0x29131b, 58, -81, -98, 53, -146, 82);
            Line(0x47212a, 52, -84, -104, 57, -156);
            using var bark = new LinearGradientBrush(new PointF(-9, -155), new PointF(9, -105), Color.White, Color.Black)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = [Rgb(0x8d3d1f), Rgb(0xe59245), Rgb(0x994626), Rgb(0x49201c)],
                    Positions = [0f, .26f, .64f, 1f]
                }
            };
            using var limb = new Pen(bark, 48) { EndCap = LineCap.Round };
            g.DrawLine(limb, -84, -104, 57, -156);
            for (int i = 0; i < 5; i++)
            {
                float y = -116 + i * 6;
                g.DrawBezier(Stroke(0x60271b, 2, 140), -68, y, -38, y - 2, 21, y - 42, 59, y - 46);
            }
            WoodOval(-88, -104, 24, 29, 0xffc767, 0xb35329, 0x592120);
            for (int j = 3; j >= 1; j--)
                WoodOval(-89, -104, j * 5, j * 7, 0xffdb88, 0xcc7437, 0xa5572f);
            Line(0xa5572f, 2, -107, -114, -97, -110);
            Line(0xa5572f, 2, -80, -93, -75, -82);
        }, .11f);
        for (int i = 0; i < 4; i++)
            Fit(.3f + .074f * i, () =>
            {
                int side = i % 2 == 0 ? 1 : -1;
                float x = side * (i >= 2 ? 74 : 54), y = side == 1 ? -151 : -109;
                float tip = side * (i < 2 ? 91 : 127);
                using var root = new GraphicsPath();
                root.AddBezier(x, y, x - side * 7, -53, side * 130, -76, tip, -10);
                root.AddBezier(tip, -10, tip - side * 38, -7, x + side * 8, -46, x - side * 13, -70);
                root.AddBezier(x - side * 13, -70, x - side * 42, -119, x - side * 18, y + 9, x, y);
                Wash(root, 0x632821, 0xbb6932, 0x4d2625, 3);
                g.DrawBezier(Stroke(0xd6813d, 4), x - 6 * side, y + 8, x, -62, tip - side * 17, -51, tip - side * 7, -20);
                g.DrawBezier(Stroke(0x5e3025, 2), x - 9 * side, y + 24, x - 16 * side, -71, tip - side * 21, -44, tip - side * 20, -26);
            }, .09f, 14);
        Fit(.59f, () =>
        {
            Line(Ink, 14, 27, -155, -6, -194);
            Line(0x9d532a, 9, 27, -155, -6, -194);
            Line(Oak, 5, 6, -183, 16, -211);
            Leaf(-4, -192, -49, -209, 13, 0x90a334);
            Leaf(-4, -192, -30, -178, 8, 0x789840);
            Line(0xf8c149, 2, -5, -192, -39, -206);
            Leaf(14, -202, 45, -218, 12, 0xdba32e);
            Leaf(14, -202, 3, -220, 8, 0xf5bd30);
            Line(0xffcd67, 2, 14, -202, 39, -214);
        }, .08f, 10);
        for (int i = 0; i < 9; i++)
            Fit(.63f + .022f * i, () =>
            {
                float x = -69 + i * 17, y = -136 - i * 6 + 8 * Sin(i * 1.7f);
                WoodOval(x, y, 16, 10, 0xa5b939, 0x304523, 0x344526);
                WoodOval(x - 3, y - 5, 12, 7, 0xbec439, 0x53691e);
                WoodOval(x + 1, y - 9, 6, 5, 0xe2d24c, 0x849321);
                if (i % 3 != 0)
                {
                    Leaf(x - 3, y - 4, x - 13, y - 18, 4, 0x6d982b);
                    Leaf(x - 4, y - 5, x + 7, y - 20, 4, 0xb8c639);
                }
                else WoodBloom(x - 5, y - 4, 4, 0xffffbb);
            });
        for (int i = 0; i < 3; i++)
            Fit(.83f + i * .045f, () =>
            {
                int x = i == 0 ? -98 : i == 1 ? 111 : -76;
                float size = 18 - i * 3, y = -5 - size;
                WoodOval(x, y, size * .43f, size, 0xffebad, 0xae6638, 0x682b20);
                WoodOval(x, y - 13, size, size * .72f, 0xff7133, 0xa31c19, 0x641c18);
                Oval(x - 5, y - 16, 4, 3.6f, Cream);
                Oval(x + 6, y - 11, 2.5f, 2.5f, Cream);
            });
    }

    private void BambooGrove()
    {
        if (Ambient)
        {
            var state = g.Save();
            g.TranslateTransform(57, -157);
            g.RotateTransform(8 * Sin(Time * 2.2f) + 24 * Guest.Brush);
            Line(0x783329, 3, 0, 0, 0, 64);
            Line(0xed9c36, 4, 0, 55, 0, 67);
            Block(-10, 12, 20, 41, 4, 0x6b3330, 0x49202b, 2);
            WoodOval(0, 32, 17, 18, 0xff9e39, 0xac1417, 0x7b2e2b);
            WoodOval(0, 32, 10, 17, 0xffed78, 0xf03a1a, 0xb4312c);
            Line(0xffc363, 3, 0, 18, 0, 46);
            Glow(0, 32, 36, 32, 0xffb93a, (int)(77 + 112 * Guest.Warmth + 28 * Sin(3 * Time)));
            g.Restore(state);
            return;
        }
        Fit(0, () =>
        {
            Oval(0, -5, 120, 13, 0x235246, 0x213f38, 3);
            if (Decor != HomeDecor.Moonlight)
            {
                using var disk = new GraphicsPath();
                disk.AddEllipse(-102, -188, 168, 168);
                Wash(disk, 0xff9e54, 0xffedb7, 0xbd8153, 2);
                WoodLight(-27, -146, 55, 41, 0xffdf6e, 234);
                WoodOval(-26, -141, 25, 25, 0xfff0ab, 0xffc441);
            }
            for (int i = 0; i < 3; i++)
            {
                float y = -104 + 19 * i;
                using var ridge = new GraphicsPath();
                ridge.AddBezier(-92, y, -47, y - 48 + i * 31, -25, y + 23, 12, y - 8);
                ridge.AddBezier(12, y - 8, 32, y - 44, 56, y - 4, 72, y - 17);
                ridge.AddLine(72, y - 17, 70, -20);
                ridge.AddLine(70, -20, -69, -20);
                ridge.CloseFigure();
                Wash(ridge, i == 0 ? 0xc7c770 : i == 1 ? 0x679264 : 0x1d5948, 0x102f2d, width: 0);
            }
            if (Decor != HomeDecor.Moonlight)
            {
                Line(0xfff2cc, 4, -35, -132, -4, -132);
                Line(0xfff2cc, 4, -10, -126, 21, -126);
                WoodLight(40, -111, 64, 61, 0xffb338, 135);
            }
            WoodLight(-31, -50, 64, 55, 0x031e25, 208);
        }, .15f);
        for (int i = 0; i < 6; i++)
            Fit(.13f + i * .067f, () =>
            {
                var state = g.Save();
                int side = i % 2 == 0 ? 1 : -1;
                g.TranslateTransform(side * (72 + 18 * (i / 2)), -7);
                g.RotateTransform((i / 2 - 1) * side * 6);
                int count = i == 1 || i == 2 ? 5 : i < 4 ? 4 : 3;
                for (int j = 1; j <= count; j++)
                {
                    float y = -39 * j;
                    Block(-9, y, 18, 39, 6, i < 2 ? 0x328367 : 0x72a94a, 0x254a39, 2.6f);
                    Line(0xd9f77e, 3, -4, y + 5, -4, y + 33);
                    Line(0x35764a, 2, 5, y + 7, 5, y + 28);
                    Line(0x254a39, 7, -9, y, 9, y);
                    Line(0xb9d963, 3, -8, y, 8, y);
                    if (j == count)
                        WoodOval(0, y, 10, 4, 0x405218, 0x123a28, 0xaccc52);
                }
                g.Restore(state);
            }, .1f, 15);
        for (int i = 0; i < 4; i++)
            Fit(.51f + i * .046f, () =>
            {
                int side = i % 2 == 0 ? 1 : -1;
                int x = 85 * side, y = -161 + (i < 2 ? 0 : 69);
                int dx = i < 2 ? -side : side;
                Line(0x264932, 4, x, y + 16, x + dx * 30, y - 8);
                for (int j = 0; j < 5; j++)
                {
                    float start = x + dx * (j * 6), h = y + 15 - j * 5;
                    float tip = start + dx * (18 + 2 * Sin(j)), end = h + (j % 2 == 0 ? -41 : 34);
                    Leaf(start, h, tip, end, 7, j % 2 == 0 ? 0x318157 : 0x145046);
                    Line(0x9cbf5c, 1.9f, start, h, (tip + start) / 2, (end + h) / 2);
                }
            });
        for (int i = 0; i < 5; i++)
            Fit(.68f + .043f * i, () =>
            {
                int x = 89 + i * 7, y = -43 + i * 10;
                Block(-x, y, 2 * x, 14, 6, 0xaf6429, 0x461c13, 2);
                Line(0xe7a442, 8, 5 - x, y + 5, x - 5, y + 5);
                Line(0xffdf7c, 3, 5 - x, y + 3, x - 5, y + 3);
                for (int j = -1; j <= 1; j++)
                    Line(0x8e5726, 2, j * 62 + 12 * (i % 2), y + 2, j * 62 + 12 * (i % 2), y + 9);
            });
        Fit(.9f, () =>
        {
            for (int side = -1; side <= 1; side += 2)
            {
                int x = 93 * side;
                for (int j = -1; j <= 1; j++)
                    Line(0x813721, 5, x + j * 6, -40, x + 10 + 6 * j, 6);
                Line(0xe78b48, 3, x, -38, x + 10, 3);
            }
            WoodLight(0, -25, 93, 28, 0x180c0b, 222);
            WoodOval(0, -34, 73, 28, 0xff8947, 0x5e151c, 0x5e151c);
            WoodOval(0, -34, 57, 19, 0x81141d, 0xde4932);
            WoodOval(0, -21, 60, 13, 0xf7cf57, 0x9c351d, 0x7f2017);
        });
    }

    private void AutumnNest()
    {
        if (Ambient)
        {
            for (int s = -1; s <= 1; s += 2)
                FallLeaf(s * 47, -19, s * (6 + 44 * Guest.Brush - 26 * Guest.Rest), .92f, s + 2);
            for (int i = 0; i < 3; i++)
            {
                float t = Time * .2f + i / 3f;
                t -= Floor(t);
                float x = 80 - 164 * t + 21 * Sin(10 * t);
                FallLeaf(x, -183 + t * 130, 64 + 85 * Sin(9 * t), .56f * Sin(PI * t), i);
            }
            return;
        }
        Fit(0, () =>
        {
            WoodOval(0, -18, 118, 28, 0xbb661f, 0x421e1b, 0x4a2926);
            WoodOval(0, -42, 100, 40, 0xf48b22, 0x683314, 0x4e1c0f);
        });
        Fit(.05f, () =>
        {
            g.DrawBezier(Stroke(0x582f27, 10), 50, -25, 123, -78, 68, -121, 93, -161);
            Line(0x78392a, 6, 82, -122, 43, -151);
            Line(0x78392a, 6, 82, -96, 122, -125);
            FallLeaf(92, -154, 13, 1.15f, 0);
            FallLeaf(57, -141, -56, 1.12f, 1);
            FallLeaf(99, -109, 44, .95f, 3);
            FallLeaf(80, -129, -18, .82f, 4);
            FallLeaf(83, -106, -61, .85f, 0);
            FallLeaf(91, -141, 62, .86f, 2);
            for (int j = 0; j < 3; j++)
                WoodOval(87 + j * 7, -128 - 6 * (j % 2), 6, 6, 0xffa366, 0xce100a, 0x722322);
        }, .12f, 12);
        for (int i = 0; i < 12; i++)
            Fit(.12f + i * .03f, () =>
            {
                float x = (i - 5.5f) * 14;
                float y = -64 + .005f * x * x;
                FallLeaf(x, y, x * .48f + 15 * Sin(i * 4), 1.26f + .22f * Cos(i * 7), i);
            }, .08f, 23);
        Fit(.46f, () =>
        {
            WoodOval(0, -49, 96, 33, 0xffcd6a, 0x9c4118, 0x7c290e);
            WoodOval(0, -41, 82, 31, 0x291014, 0x6a2817, 0x87331c);
            WoodLight(20, -34, 54, 34, 0xf47121, 180);
            for (int i = -5; i <= 5; i++)
            {
                int x = i * 14, y = -72 + i * i / 2;
                Line(0x994625, 3, x - 4, y - 4, x + 3, y + 8);
                Line(0xffcd6b, 2, x - 1, y - 4, x + 6, y + 8);
            }
            for (int i = 0; i < 9; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                g.DrawBezier(Stroke(i % 3 == 0 ? 0xffce6d : 0xcc7630, 3),
                    side * (60 + 4 * i), -65 + i * 4, side * 126, -52,
                    side * 81, -8, side * 47, -9 - i * 2);
            }
            WoodBed(66, 0xffce4c, 0xd18a26);
        });
        for (int i = 0; i < 12; i++)
            Fit(.52f + i * .026f, () =>
            {
                int side = i % 2 == 0 ? -1 : 1;
                int j = i / 2;
                FallLeaf(side * (71 - j * 7), -51 + 8 * j, side * (48 + j * 6), 1.13f, i + 3);
            }, .08f, 19);
        for (int i = 0; i < 2; i++)
            Fit(.85f + i * .068f, () =>
            {
                int x = i == 0 ? -93 : 85;
                WoodOval(x, -12, 10, 14, 0xed9037, 0x752819, 0x4f1f1b);
                Line(0xffb049, 3, x - 5, -16, x - 3, -7);
                WoodOval(x, -21, 13, 7, 0xb45523, 0x491412, 0x461016);
                Line(0x652921, 4, x, -26, x + 4, -32);
                for (int j = 0; j < 3; j++)
                {
                    int bx = x + 12 + 8 * j, by = -11 - j % 2 * 11;
                    WoodOval(bx, by, 6, 6, 0xff9738, 0xa51b22, 0x872021);
                    Oval(bx - 1, by - 2, 2, 1.5f, 0xffb677);
                }
            });
    }

    private void FallLeaf(float x, float y, float angle, float scale, int index)
    {
        if (scale < .05f) return;
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        g.ScaleTransform(scale, scale);
        int color = (index % 5) switch
        {
            0 => 0xe34a24, 1 => 0xffb229, 2 => 0xd87318, 3 => 0xef8435, _ => 0x9a992c
        };
        using var blade = new GraphicsPath();
        blade.AddPolygon([new PointF(0,0), new(-17,-11), new(-10,-12), new(-19,-29),
            new(-8,-25), new(0,-44), new(8,-25), new(18,-30), new(11,-13), new(16,-12)]);
        Wash(blade, color, 0x8a2611, 0x672a15, 1.5f);
        Poly(index % 3 == 0 ? 0xff8527 : 0xffbf39, 0, 0, new(-2,-4), new(-12,-10), new(-6,-11), new(-15,-25),
            new(-7,-22), new(0,-39));
        Line(0x9c4821, 2, 0, 3, 0, -30);
        Line(0x9c4821, 1.7f, -10, -20, 0, -11);
        Line(0x9c4821, 1.7f, 10, -20, 0, -11);
        g.Restore(state);
    }
}
