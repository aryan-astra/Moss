using System.Drawing.Drawing2D;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class CottageArt
{
    private const int Brass = 0xffc76c;

    private void VelvetCushion()
    {
        if (Ambient)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Tassel(side, 5 * Sin(Time * 2.6f + side));
                float light = (1 + Sin(Time * 2.4f + side)) / 2;
                Star(68 * side, -59, 3 + 7 * light, 0xfff2b0);
                Star(88 * side, -48, 6 - light * 3, Cream);
            }
            return;
        }

        Oval(0, 3, 117, 11, 0x372438, alpha: 58);
        Fit(0, () =>
        {
            using var bottom = new GraphicsPath();
            bottom.AddBezier(-99, -24, -77, -57, 73, -56, 99, -24);
            bottom.AddBezier(99, -24, 109, 21, -110, 21, -99, -24);
            Wash(bottom, 0xb94773, 0x5c204a);
        }, .12f);
        // Rolled velvet bolsters with a little fan of pleats under each button.
        for (int side = -1; side <= 1; side += 2)
        {
            Fit(side < 0 ? .1f : .23f, () =>
            {
                var saved = g.Save();
                g.TranslateTransform(side * 49, -52);
                g.RotateTransform(side * 16);
                using var roll = new GraphicsPath();
                roll.AddBezier(-38, -12, -42, -41, 31, -43, 37, -18);
                roll.AddBezier(37, -18, 57, 19, 29, 38, 0, 34);
                roll.AddBezier(0, 34, -34, 42, -53, 16, -38, -12);
                Wash(roll, 0x54d1bd, 0x15546c);
                g.DrawBezier(Stroke(0xffcd74, 3), -33, -17, -22, -34, 27, -35, 33, -13);
                for (int i = 0; i < 8; i++)
                {
                    float angle = Tau * i / 8;
                    Leaf(6 * side, -6, 6 * side + 24 * Cos(angle), -6 + 18 * Sin(angle), 2.4f, 0x197582);
                }
                Oval(6 * side, -6, 7, 7, Brass, 0x6f422f, 2);
                Oval(6 * side - 2, -8, 2, 2, Cream);
                g.Restore(saved);
            }, .15f, 32, side * 24);
        }
        Fit(.36f, () =>
        {
            using var velvet = new GraphicsPath();
            velvet.AddBezier(-109, -37, -88, -66, -38, -45, 0, -44);
            velvet.AddBezier(0, -44, 44, -45, 77, -66, 109, -37);
            velvet.AddBezier(109, -37, 92, 20, -90, 20, -109, -37);
            Wash(velvet, 0xff9493, 0xb72b68);
            for (int j = -4; j <= 4; j++)
            {
                float x = 21 * j;
                Leaf(x, -24 - j * j, x * .84f, -8 - j * j * .68f, 3, 0xa2265a);
                Oval(x, -24 - j * j, 2.7f, 1.8f, 0xffdfa1);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                int x = side * 82;
                Poly(0xb63a69, Brass, 2.5f, new(x, -38), new(x + 7, -31), new(x, -24), new(x - 7, -31));
                Oval(x, -31, 2.5f, 2.5f, Cream);
            }
        }, .17f, 44);
        Fit(.51f, () =>
        {
            using var seam = new GraphicsPath();
            seam.AddBezier(-107, -34, -81, 10, 84, 10, 107, -34);
            g.DrawPath(Stroke(0x8b4c36, 7), seam);
            g.DrawPath(Stroke(Brass, 4), seam);
            for (int i = -7; i <= 7; i++)
                Line(Cream, 2, i * 13 - 1, -1.5f - i * i * .4f, i * 13 + 1, -.4f - i * i * .4f);
        }, .11f, 8);
        for (int side = -1; side <= 1; side += 2)
            Fit(side < 0 ? .62f : .73f, () =>
            {
                Oval(105 * side, -36, 9, 9, Brass, Ink, 2.6f);
                Oval(105 * side, -36, 4.5f, 4.5f, 0x0d9796, Oak, 1.8f);
                if (Progress < 1) Tassel(side, 0);
            }, .1f, 11, side * 8);
        Fit(.83f, () =>
        {
            Oval(0, -13, 65, 14, 0x96315d);
            Oval(0, -16, 66, 14, 0xffaf9d, 0xffdcac, 2.8f);
        }, .11f, 10);
        Fit(.92f, () =>
        {
            Oval(0, -9, 51, 9, 0xc35270, alpha: 150);
            for (int side = -1; side <= 1; side += 2)
                Star(58 * side, -15, 6, Cream);
        }, .08f, 6);
    }

    private void Tassel(int side, float swing)
    {
        var saved = g.Save();
        g.TranslateTransform(105 * side, -30);
        g.RotateTransform(swing - side * 11);
        Line(Ink, 6, 0, 0, 0, 13);
        Line(Brass, 3, 0, 0, 0, 13);
        using var fringe = new GraphicsPath();
        fringe.AddBezier(-5, 14, -5, 23, -7, 24, -11, 33);
        fringe.AddBezier(-11, 33, -6, 38, 6, 38, 11, 33);
        fringe.AddBezier(11, 33, 7, 24, 5, 23, 5, 14);
        fringe.CloseFigure();
        Wash(fringe, 0xffec84, 0xe97a2b);
        for (int i = -1; i <= 1; ++i) Line(0xffef98, 2, i * 2, 18, i * 5, 32);
        Oval(0, 12, 6, 5, Honey, Ink, 2.4f);
        Line(Cream, 1.8f, -4, 12, 4, 12);
        g.Restore(saved);
    }

    private void MoonBasket()
    {
        if (Ambient)
        {
            var saved = g.Save();
            g.TranslateTransform(0, -162);
            g.RotateTransform(7 * Sin(Time * 1.8f));
            Line(Ink, 3.8f, 0, 0, 0, 22);
            Line(Brass, 1.6f, 0, 0, 0, 22);
            Glow(0, 34, 29, 29, 0xffdf87, 80 + (int)(34 * Cos(Time * 3)));
            using var moon = new GraphicsPath();
            moon.AddBezier(2, 18, -22, 18, -18, 51, 5, 46);
            moon.AddBezier(5, 46, 10, 45, 13, 42, 14, 38);
            moon.AddBezier(14, 38, -1, 42, -8, 27, 2, 18);
            Wash(moon, 0xfff6ad, 0xffb752, 0x783f37, 2);
            Star(9, 26, 6, 0xffe790);
            g.Restore(saved);
            for (int i = 0; i < 3; i++)
                Star(-74 + 11 * i, -32 - 8 * i, 4 + 2 * Sin(i + Time * 2.3f), Cream);
            return;
        }

        Oval(0, 3, 102, 12, 0x352332, alpha: 68);
        Fit(0, () => Oval(0, -8, 87, 16, Oak, Ink, 3), .12f);
        Fit(.12f, () =>
        {
            using var handle = new GraphicsPath();
            handle.AddBezier(-96, -41, -96, -205, 96, -205, 96, -41);
            g.DrawPath(Stroke(Ink, 18), handle);
            g.DrawPath(Stroke(0xb26936, 12), handle);
            g.DrawPath(Stroke(0xf4bf72, 6), handle);
            using var twist = new Pen(Rgb(0x834028), 3) { DashPattern = [1.2f, 3.3f] };
            g.DrawPath(twist, handle);
        }, .18f, 46);
        Fit(.225f, () =>
        {
            using var basket = new GraphicsPath();
            basket.AddBezier(-106, -62, -89, -107, 89, -107, 106, -62);
            basket.AddBezier(106, -62, 110, 21, -110, 21, -106, -62);
            Wash(basket, 0x663334, 0xcc8852);
            for (int i = -7; i <= 7; i++)
                Line(0xe6a05b, 5, i * 13, -85 + .39f * i * i, i * 10, -16);
            for (int i = 0; i < 4; i++)
                g.DrawBezier(Stroke(0xaa5e35, 4), -99, -61 + 8 * i, -69, -100 + 7 * i,
                    69, -100 + 7 * i, 99, -61 + 8 * i);
        }, .13f);
        Fit(.33f, () =>
        {
            Oval(0, -53, 92, 29, 0x5c4978, Ink, 2);
            Oval(0, -49, 87, 28, 0xc3a9e0);
            for (int i = -2; i <= 2; i++) Star(26 * i, -61 + 2 * i * i, 5, Cream);
        }, .12f, 26);
        for (int row = 0; row < 5; row++)
            Fit(.42f + row * .046f, () =>
            {
                float w = 78 + 6 * row;
                for (int j = 0; j < 13; j++)
                {
                    float f = (j - 6) / 6f, x = w * f, y = 2 - 10 * row - f * f * (15 + row);
                    bool raised = (j + row) % 2 == 0;
                    float half = w / 12 - 2;
                    Line(0x733c30, 13, x - half, y + f * 2, x + half, y - f * 2);
                    Line(raised ? 0xe8a65a : 0xb56936, 10, x - half, y + f * 2, x + half, y - f * 2);
                    if (raised)
                        g.DrawBezier(Stroke(0xffd98e, 2.7f), x - half, y, x - 2, y - 5, x + 2, y - 5, x + half, y);
                    else
                        Line(0xeeae61, 4, x - .6f * f, y - 4, x + .6f * f, y + 4);
                }
            }, .06f, 12);
        Fit(.645f, () =>
        {
            using var lip = new GraphicsPath();
            lip.AddBezier(-109, -64, -81, -11, 72, -12, 109, -64);
            g.DrawPath(Stroke(Ink, 16), lip);
            g.DrawPath(Stroke(0xfec877, 11), lip);
            using var weave = new Pen(Rgb(0x99542d), 7) { DashPattern = [1.2f, 1.3f] };
            g.DrawPath(weave, lip);
        });
        Fit(.69f, () =>
        {
            using var quilt = new GraphicsPath();
            quilt.AddBezier(-86, -64, -46, -82, 62, -69, 71, -42);
            quilt.AddBezier(71, -42, 44, -28, 58, -2, 29, 4);
            quilt.AddBezier(29, 4, -27, 17, -44, -8, -83, -3);
            quilt.AddBezier(-83, -3, -76, -33, -102, -43, -86, -64);
            Wash(quilt, 0xb1c4ff, 0x625299);
            var saved = g.Save();
            g.SetClip(quilt);
            for (int x = -114; x <= 114; x += 21)
            {
                Line(0x434790, 5, x, -67, x + 18, 9, 108);
                Line(0xffeeea, 1.6f, x + 7, -67, x + 25, 9, 180);
            }
            for (int y = -12; y > -66; y -= 19)
                g.DrawBezier(Stroke(0xc6cafd, 4), -96, y, -43, y - 4, 7, y + 21, 75, y + 6);
            g.Restore(saved);
            for (int i = 0; i < 6; i++)
                Line(0xf9d0cc, 3, -77 + 9 * i, -6, -80 + 9 * i, 2 + i * .7f);
        }, .15f, 24, -24);
        Fit(.82f, () => Oval(0, -13, 53, 15, 0x6c659d, 0xe2ceff, 3));
        Fit(.9f, () =>
        {
            var saved = g.Save();
            g.TranslateTransform(-75, -117);
            g.RotateTransform(-32);
            for (int side = -1; side <= 1; side += 2)
            {
                Poly(0xb84d7e, Ink, 2.5f, new(0, 0), new(22 * side, 24), new(9 * side, 21), new(5 * side, 30));
                Oval(13 * side, 0, 14, 12, 0xef84a4, Ink, 2.8f);
                Leaf(0, 0, 18 * side, -4, 3, 0xb24074);
            }
            Oval(0, 0, 7, 8, 0xffc37e, Ink, 2.4f);
            g.Restore(saved);
        }, .1f, 16, -11);
    }

    private void Kennel()
    {
        if (Ambient)
        {
            float flick = Sin(Time * 3);
            Line(0xfff2ac, 2, 85 + 5 * flick, -15, 98 + 3 * flick, -15);
            Star(97 + 4 * flick, -15, 4 + flick, Cream);
            var saved = g.Save();
            g.TranslateTransform(-68, -101);
            g.RotateTransform(8 * Sin(Time * 2.7f));
            Line(Ink, 3, 0, 0, 0, 16);
            Oval(0, 21, 10, 10, 0x37b395, Ink, 3);
            Star(0, 21, 6, Cream);
            g.Restore(saved);
            return;
        }
        Oval(5, 2, 126, 12, 0x302030, alpha: 66);
        Fit(0, () => Beam(-92, -11, 182, 14), .095f, 12);
        Fit(.08f, () =>
        {
            Poly(0xa3643c, Ink, 3, new(82, -3), new(115, -18), new(115, -120), new(82, -100));
            for (int i = 0; i < 6; i++) Line(0x783b2c, 2, 86, -16 - i * 15, 113, -28 - i * 15);
            Line(0xf2a757, 3, 110, -24, 110, -108);
        }, .1f, 18, 11);
        for (int i = 0; i < 7; i++)
            Fit(.15f + i * .035f, () =>
            {
                float y = -26 - i * 14;
                Block(-84, y, 168, 16, 1, i % 2 == 0 ? 0xf9b45a : 0xffc676, 0x9a4c30, 2);
                Line(0xffe7a0, 2, -81, y + 4, 81, y + 4);
                for (int j = -1; j <= 1; j += 2)
                    g.DrawBezier(Stroke(0xcf7640, 1.5f), 59 * j, y + 11, 67 * j, y + 8, 72 * j, y + 14, 80 * j, y + 9);
            }, .055f, 18, i % 2 == 0 ? -21 : 19);
        Fit(.39f, () =>
        {
            Poly(0xf5ab54, Oak, 3, new(-84, -107), new(0, -176), new(85, -107));
            for (int i = -1; i <= 1; i += 2)
            {
                Block(i * 82 - 5, -104, 10, 99, 2, 0xc05c32, Ink, 3);
                Line(Brass, 2, i * 82 - 2, -103, i * 82 - 2, -10);
                Oval(i * 82, -15, 2.5f, 2.5f, Cream, Oak, 2);
            }
        });
        Fit(.46f, () =>
        {
            using var entry = new GraphicsPath();
            entry.AddArc(-48, -108, 96, 90, 180, 180);
            entry.AddLine(48, -63, 48, -12);
            entry.AddLine(48, -12, -48, -12);
            entry.CloseFigure();
            g.DrawPath(Stroke(Ink, 18), entry);
            g.DrawPath(Stroke(0xffe8a8, 12), entry);
            Wash(entry, 0x2c1c31, 0x884e46);
            for (int j = -1; j <= 1; j++) Line(0x311e29, 2, 22 * j, -96 + 8 * j * j, 22 * j, -18, 130);
        }, .09f, 23);
        Fit(.54f, () =>
        {
            Poly(0xa82e34, Ink, 4, new(-99, -101), new(0, -183), new(32, -192),
                new(129, -123), new(128, -105), new(98, -91), new(0, -160), new(-98, -88));
            Poly(0xe95735, Ink, 3, new(0, -181), new(32, -192), new(129, -123), new(98, -105));
            for (int j = 1; j <= 4; j++)
                Line(0x993131, 2, j * 19, -181 + 14.7f * j, 33 + j * 19, -191 + 13.5f * j);
        }, .1f, 29);
        for (int side = -1; side <= 1; side += 2)
            Fit(side == -1 ? .61f : .66f, () =>
            {
                Line(Ink, 23, 0, -177, 99 * side, -100);
                Line(0xcf3236, 16, 0, -177, 99 * side, -100);
                Line(0xff9362, 4, 1 * side, -182, 99 * side, -106);
                Oval(96 * side, -101, 3, 3, Brass, Ink, 1.6f);
            }, .08f, 18, 6 * side);
        Fit(.73f, () =>
        {
            Line(Ink, 16, -18, -133, 18, -133);
            for (int side = -1; side <= 1; side += 2)
                for (int y = -139; y <= -127; y += 12)
                    Oval(19 * side, y, 8, 8, 0xfff1c7, Ink, 3);
            Line(0xfff1c7, 11, -19, -133, 19, -133);
            Oval(-68, -103, 4, 4, Brass, Ink, 2);
        }, .08f);
        Fit(.785f, () =>
        {
            Oval(0, -5, 56, 12, 0xb62b39, Ink, 3);
            Oval(0, -9, 53, 10, 0xec5746, 0xffc181, 2);
            for (int i = -4; i <= 4; i++) Line(Cream, 2, i * 10, -13, i * 10 + 4, -5, 140);
        }, .08f, 9);
        Fit(.85f, () =>
        {
            Oval(-97, -9, 16, 16, 0xb0c941, Ink, 3);
            g.DrawBezier(Stroke(Cream, 3), -112, -11, -93, -7, -101, -22, -90, -23);
            g.DrawBezier(Stroke(Cream, 3), -101, 5, -95, -5, -85, 1, -83, -12);
        }, .09f, 26, -14);
        Fit(.92f, () =>
        {
            Poly(0x308584, Ink, 3, new(71, -15), new(110, -15), new(117, 3), new(63, 3));
            Line(0x7cdbc1, 3, 72, -8, 108, -8);
            Oval(90, -15, 21, 6, 0x70c9eb, Ink, 3);
        }, .08f, 11);
    }
}
