using System.Drawing.Drawing2D;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class CottageArt
{
    private const int Brass = 0xffc76c;

    // The lit crest curves down towards the observer. Contact shadow falls
    // on the fur behind it, while the stitched face stays in front.
    private void PaddedRoll(float span, float side, float dip, int light, int fabric, int shade)
    {
        float bend = (4 * dip - side) / 3;
        using var crest = new GraphicsPath();
        crest.AddBezier(-span, side, -.67f * span, bend, .67f * span, bend, span, side);
        g.DrawPath(Stroke(0x260e1d, 12, 23), crest);
        g.DrawPath(Stroke(0x290b21, 8, 45), crest);
        using var cushion = (GraphicsPath)crest.Clone();
        cushion.AddBezier(span, side, span - 2, 1, .64f * span, 11, 0, 11);
        cushion.AddBezier(0, 11, -.64f * span, 11, 1 - span, 1, -span, side);
        Wash(cushion, light, shade, shade, 2.3f);
        var saved = g.Save();
        g.SetClip(cushion);
        g.DrawPath(Stroke(fabric, 26), crest);
        g.DrawPath(Stroke(light, 12, 150), crest);
        g.Restore(saved);
        g.DrawPath(Stroke(fabric, 5), crest);
        g.DrawPath(Stroke(light, 2.6f), crest);
    }

    private void CushionFront()
    {
        PaddedRoll(99, -29, -12, 0xffaf9e, 0xcd3e69, 0x621839);
        g.DrawBezier(Stroke(0x702342, 6), -98, -26, -75, 14, 75, 14, 98, -26);
        g.DrawBezier(Stroke(Brass, 3.2f), -98, -26, -75, 14, 75, 14, 98, -26);
        for (int i = -5; i <= 5; i++)
        {
            float x = 15 * i, y = -5 - .4f * i * i;
            Leaf(x - 4, y + 3, x + 2, y - 3, 1.3f, 0x9a2353);
            Cabochon(x, y, 2.7f, 2.2f, 0xfff4ba, 0xd67c36, Oak, 1);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Cabochon(79 * side, -24, 12, 9, 0xffa49e, 0x943358, 0x911f41, 1.4f);
            Star(79 * side, -24, 6.5f, Brass);
        }
    }

    private void BasketFront()
    {
        PaddedRoll(93, -37, -13, 0xffdfaa, 0xbf753d, 0x6d3427);
        for (int i = -6; i <= 6; i++)
        {
            float x = i * 13, y = -5 - .36f * i * i;
            Cabochon(x, y, 9, 6, 0xffd58f, 0x935022, 0x51251c, 1.3f);
            Line(0xffcd7b, 3.4f, x - 2, y - 4, x + 2, y + 4);
        }
        using var flap = new GraphicsPath();
        flap.AddBezier(-78, -32, -39, -27, -24, -9, 41, -16);
        flap.AddBezier(41, -16, 37, -9, 37, 4, 34, 7);
        flap.AddBezier(34, 7, -4, 17, -58, -3, -72, -1);
        flap.CloseFigure();
        Wash(flap, 0xa2bef9, 0x534984, 0x47335c, 2);
        var saved = g.Save();
        g.SetClip(flap);
        for (int i = -4; i <= 3; i++)
        {
            int x = 17 * i;
            Line(0x342b66, 5, x - 1, -31, x - 13, 16, 130);
            Line(0xb6d0ff, 2.2f, x + 2, -31, x - 10, 16, 186);
        }
        g.DrawBezier(Stroke(0xffc5c5, 2.6f), -82, -15, -42, -16, -11, 11, 40, -1);
        g.Restore(saved);
        g.DrawBezier(Stroke(0x372342, 12, 66), -77, -31, -39, -27, -24, -9, 41, -16);
        g.DrawBezier(Stroke(0xf6d1e1, 4), -77, -31, -39, -27, -24, -9, 41, -16);
        for (int i = 0; i < 5; i++)
            Line(0xffcbbd, 2.6f, -64 + i * 9, -4 + i, -66 + i * 9, 3 + i * 1.4f);
    }

    private void KennelFront()
    {
        for (int side = -1; side <= 1; side += 2)
        {
            // Inner reveal, sunlit lintel return and brass peg.
            Poly(0x7d3d2c, 0x56261d, 2, new(47 * side, -65), new(39 * side, -57),
                new(39 * side, -14), new(49 * side, -8));
            Line(0xe4a154, 3, 47 * side, -61, 47 * side, -12);
            Cabochon(51 * side, -36, 3.4f, 3.8f, 0xffed9b, 0x9a552c, Oak, 1);
        }
        PaddedRoll(57, -23, -10.5f, 0xffb478, 0xc73c33, 0x751c2e);
        for (int i = -5; i <= 5; i++)
        {
            float y = -.27f * i * i;
            Line(Cream, 1.7f, 9 * i - 2, y - 2, 9 * i + 2, y - 2, 193);
        }
        Cabochon(0, 2, 11, 6, 0xffda70, 0xb7692d, 0x72301c, 1.5f);
        Cabochon(0, 2, 3, 3, 0x6eb7a4, 0x186a65, 0x412632, .8f);
    }

    private void VelvetCushion()
    {
        if (Ambient)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Tassel(side, 5 * Sin(Time * 2.6f + side) - 13 * side * Guest.Brush);
                float light = (1 + Sin(Time * 2.4f + side)) / 2 * (1 - Guest.Rest * .8f);
                Star(68 * side, -59, 3 + 7 * light, 0xfff2b0);
                Star(88 * side, -48, 6 - light * 3, Cream);
                float hem = -87 + 6 * Guest.Inside;
                WaterCurve(0xffbf84, 3, 68 * side, hem, 53 * side, hem - 11, 42 * side, -94, 32 * side, -109);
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
                using var satin = new PathGradientBrush(roll)
                {
                    CenterPoint = new(-11, -17), CenterColor = Rgb(0x79e0cf), SurroundColors = [Rgb(0x10394f)]
                };
                g.FillPath(satin, roll);
                g.DrawPath(Stroke(0x143b4d, 2.3f), roll);
                g.DrawBezier(Stroke(0xffcd74, 3), -33, -17, -22, -34, 27, -35, 33, -13);
                for (int i = 0; i < 8; i++)
                {
                    float angle = Tau * i / 8;
                    Leaf(6 * side, -6, 6 * side + 24 * Cos(angle), -6 + 18 * Sin(angle), 2.4f, 0x197582);
                }
                Cabochon(6 * side, -6, 7, 7, Cream, 0xc4782b, 0x6f422f, 2);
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
            Cabochon(0, -15, 72, 24, 0xffc291, 0x98143f, 0xffcea8, 2);
            Hollow(0, -21, 62, 17, 0x791c4b, 0xe18a8e);
        }, .11f, 10);
        Fit(.92f, () =>
        {
            Glow(0, -18, 49, 13, 0x4e1334, 130);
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
            g.RotateTransform(7 * Sin(Time * 1.8f) + 15 * Guest.Brush);
            Line(Ink, 3.8f, 0, 0, 0, 22);
            Line(Brass, 1.6f, 0, 0, 0, 22);
            Glow(0, 34, 36, 36, 0xffdf87, (int)(68 + 107 * Guest.Warmth + 26 * Cos(Time * 3)));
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

        Oval(0, 2, 102, 12, 0x352332, alpha: 68);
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
            Cabochon(0, -53, 92, 29, 0xe2ccfa, 0x504375, 0x3b254a, 2);
            Hollow(0, -46, 81, 26, 0x322345, 0xa596bd);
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
        Fit(.82f, () => Hollow(0, -26, 59, 22, 0x30213e, 0x8e78b8));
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
            // The ball rolls out of the doorway as the dog comes in.
            var roll = g.Save();
            g.TranslateTransform(-97 - 16 * Guest.Inside, -9 - 3 * Guest.Brush);
            g.RotateTransform(-57 * Guest.Inside);
            TennisBall();
            g.Restore(roll);
            float flick = Sin(Time * 3);
            Line(0xfff2ac, 2, 85 + 5 * flick, -15, 98 + 3 * flick, -15);
            Star(97 + 4 * flick, -15, 4 + flick, Cream);
            var saved = g.Save();
            g.TranslateTransform(-68, -101);
            g.RotateTransform(8 * Sin(Time * 2.7f) + 16 * Guest.Brush);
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
            var saved = g.Save();
            g.SetClip(entry);
            Hollow(0, -56, 57, 63, 0x221021, 0x995242);
            g.DrawPath(Stroke(0x170b20, 20, 125), entry);
            g.Restore(saved);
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
            Cabochon(0, -12, 56, 18, 0xfa806d, 0xa32036, Ink, 2.2f);
            Hollow(0, -17, 47, 12, 0x7f1224, 0xf67c50);
            for (int i = -4; i <= 4; i++) Line(Cream, 2, i * 10, -13, i * 10 + 4, -5, 140);
        }, .08f, 9);
        if (Progress < 1) Fit(.85f, () =>
        {
            var state = g.Save();
            g.TranslateTransform(-97, -9);
            TennisBall();
            g.Restore(state);
        }, .09f, 26, -14);
        Fit(.92f, () =>
        {
            Poly(0x308584, Ink, 3, new(71, -15), new(110, -15), new(117, 3), new(63, 3));
            Line(0x7cdbc1, 3, 72, -8, 108, -8);
            Oval(90, -15, 21, 6, 0x70c9eb, Ink, 3);
        }, .08f, 11);
    }

    private void TennisBall()
    {
        Cabochon(0, 0, 16, 16, 0xe8ed76, 0x7f9837, Ink, 3);
        g.DrawBezier(Stroke(Cream, 3), -15, -2, 4, 2, -4, -13, 7, -14);
        g.DrawBezier(Stroke(Cream, 3), -4, 14, 2, 4, 12, 10, 14, -3);
    }
}
