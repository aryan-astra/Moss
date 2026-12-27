using System.Drawing.Drawing2D;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class CottageArt
{
    private const int Pine = 0x294435;

    private void ToadstoolFront()
    {
        using var turf = new GraphicsPath();
        turf.AddBezier(-71, -32, -41, -6, 43, -6, 71, -32);
        g.DrawPath(Stroke(0x231428, 12, 38), turf);
        turf.AddBezier(71, -32, 83, 23, -87, 23, -71, -32);
        Wash(turf, 0xbfd64a, 0x28512d, Pine, 2.4f);
        for (int i = -5; i <= 5; i++)
        {
            float x = i * 13, y = -3 - .64f * i * i;
            Cabochon(x, y, 13, 8 + i % 2, 0xe3f27a, 0x416927, 0x365222, 1.1f);
            Leaf(x, y + 3, x - 4, y - 4, 1.9f, 0xb1d848);
            Leaf(x, y + 3, x + 5, y - 5, 1.9f, 0x7db13b);
            Oval(x - 5, y - 4, 1.5f, 1.3f, Cream);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Frond(57 * side, -9, -13 * side, -21, 0x94bb36);
            Frond(61 * side, -10, 8 * side, -31, 0x6c972d);
            for (int j = 0; j < 5; j++)
                Oval(53 * side + 4.7f * Cos(j * Tau / 5), -17 + 4 * Sin(j * Tau / 5), 4, 4, 0xffebcb);
            Cabochon(53 * side, -17, 3.8f, 3.8f, 0xffdb4d, 0xed8829, 0x9c6224, 1);
        }
    }

    private void HollowFront()
    {
        using var root = new GraphicsPath();
        root.AddBezier(-66, -47, -43, 0, 27, -9, 61, -44);
        g.DrawPath(Stroke(0x2a1223, 12, 55), root);
        g.DrawPath(Stroke(0x56291c, 9), root);
        g.DrawPath(Stroke(0xda8c4c, 5.5f), root);
        root.AddBezier(61, -44, 73, 17, -62, 29, -66, -47);
        Wash(root, 0xfaaf60, 0x713621, 0x623021, 2.4f);
        g.DrawBezier(Stroke(0xe79443, 2.8f), -60, -34, -43, 9, 30, -5, 53, -25);
        for (int j = -5; j <= 5; j++)
        {
            float x = j * 11, y = -1 - .52f * j * j;
            Leaf(x - 10, y + 3, x + 9, y - 8, 6.5f, 0x694125);
            Leaf(x - 9, y + 3, x + 10, y - 8, 5, j % 2 == 0 ? 0xe3a83a : 0x9db84a);
            Line(0xffda6a, 1.6f, x - 7, y + 3, x + 3, y - 4);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            MossTuft(side * 46, -6, 14);
            Frond(46 * side, -12, 12 * side, -24, 0x638a2f);
        }
    }

    private void MossTuft(float x, float y, float radius)
    {
        Cabochon(x, y, radius, radius * .65f, 0xc5df57, 0x426d2d, Pine, 1.8f);
        for (int i = -1; i <= 1; i++)
            Oval(x + radius * i * .42f, y - radius * (.37f - i * i * .1f), 2.4f, 1.6f, 0xe3e76e);
    }

    private void Frond(float x, float y, float dx, float dy, int color)
    {
        float size = Sqrt(dx * dx + dy * dy) * .27f;
        Leaf(x, y, x + dx, y + dy, size + 2, Pine);
        Leaf(x, y, x + dx, y + dy, size - .7f, color);
        Line(0xf5e17d, 2, x, y, x + dx * .75f, y + dy * .75f, 185);
    }

    private void Toadstool()
    {
        if (Ambient)
        {
            for (int i = 0; i < 5; i++)
            {
                float t = Time * 1.3f + i * 2.3f;
                float x = (i % 2 == 0 ? 1 : -1) * (87 + Sin(t) * 22 - 32 * Guest.Inside);
                float y = -66 + 21 * Cos(t * 1.2f) - i * 6;
                float r = 2.7f + Sin(t * 1.9f);
                Glow(x, y, 5 * r, 5 * r, 0xffe96a, 170);
                Oval(x, y, r, r, 0xffffc3);
            }
            Glow(0, -116, 39, 36, 0xffed86, (int)(77 + 115 * Guest.Warmth + 30 * Sin(Time * 2.6f)));
            return;
        }
        Oval(0, 0, 129, 13, 0x122421, alpha: 75);
        Fit(0, () => Oval(0, -8, 116, 15, 0x487043, Pine, 3));
        for (int j = 0; j < 5; j++)
            Fit(.06f + j * .025f, () => MossTuft(42 * (j - 2), -15, 30));
        Fit(.18f, () =>
        {
            using var stem = new GraphicsPath();
            stem.AddBezier(-76, -22, -75, -63, -40, -108, -62, -148);
            stem.AddLine(-62, -148, 63, -148);
            stem.AddBezier(63, -148, 42, -88, 78, -59, 76, -22);
            stem.AddBezier(76, -22, 61, 2, -64, 2, -76, -22);
            using var stemLight = new LinearGradientBrush(stem.GetBounds(), Rgb(0xe2a46d), Rgb(0xae6032), 0f);
            stemLight.InterpolationColors = new ColorBlend
            {
                Colors = [Rgb(0xbb683d), Rgb(0xffe4a7), Rgb(0xffc475), Rgb(0x894326)],
                Positions = [0, .19f, .7f, 1]
            };
            g.FillPath(stemLight, stem);
            g.DrawPath(Stroke(0x803627, 2.5f), stem);
            for (int side = -1; side <= 1; side += 2)
            {
                g.DrawBezier(Stroke(0xffeda2, 4), side * 64, -27, side * 62, -65,
                    side * 43, -92, side * 47, -127);
                for (int j = 0; j < 3; j++)
                    Oval((64 - j * 4) * side, -42 - j * 12, 2, 3, 0xb67649);
            }
        }, .13f, 28);
        Fit(.3f, () =>
        {
            using var entrance = new GraphicsPath();
            entrance.AddBezier(-48, -15, -57, -125, 49, -133, 50, -15);
            entrance.CloseFigure();
            g.DrawPath(Stroke(0x9b5336, 17), entrance);
            g.DrawPath(Stroke(0xdf8d44, 10), entrance);
            Wash(entrance, 0x442238, 0x9c5539);
            var saved = g.Save();
            g.SetClip(entrance);
            Hollow(0, -55, 53, 64, 0x281224, 0x94542a);
            g.DrawPath(Stroke(0x160a18, 15, 100), entrance);
            g.Restore(saved);
            for (int i = -3; i <= 3; i++)
                Oval(i * 12, -90 + i * i * 3, 2.7f, 3.3f, 0xffcd74);
        }, .1f, 23);
        Fit(.39f, () =>
        {
            // Curved gills lead the eye back to the narrow stem.
            Oval(0, -138, 112, 25, 0xf7bd7a, Ink, 3.8f);
            for (int i = -8; i <= 8; i++)
                g.DrawBezier(Stroke(0xb86745, 2.7f), i * 13, -141, i * 11, -130, i * 9, -128, i * 6, -116);
        }, .08f);
        Fit(.455f, () =>
        {
            using var cap = new GraphicsPath();
            cap.AddBezier(-112, -136, -106, -168, -43, -217, -8, -215);
            cap.AddBezier(-8, -215, 51, -222, 107, -162, 112, -136);
            cap.AddBezier(112, -136, 92, -113, 44, -145, 0, -127);
            cap.AddBezier(0, -127, -54, -112, -91, -141, -112, -136);
            using var gloss = new PathGradientBrush(cap)
            {
                CenterColor = Rgb(0xff9a51), CenterPoint = new(-36, -186),
                SurroundColors = [Rgb(0xad1832)]
            };
            g.FillPath(gloss, cap);
            g.DrawPath(Stroke(0x7b2837, 3.5f), cap);
            g.DrawBezier(Stroke(0xffae64, 5), -77, -173, -58, -192, -31, -204, -14, -208);
            g.DrawBezier(Stroke(0xff9b52, 3), 4, -134, 38, -149, 78, -122, 103, -140);
        }, .125f, 19);
        for (int i = 0; i < 6; i++)
        {
            (int x, int y, int r) = i switch
            {
                0 => (-81, -151, 9), 1 => (75, -154, 13), 2 => (-34, -170, 17),
                3 => (40, -183, 12), 4 => (-6, -196, 8), _ => (8, -153, 9)
            };
            Fit(.55f + i * .023f, () =>
            {
                Oval(x, y + 2, r, r * .75f, 0x9d372b);
                Cabochon(x, y, r, r * .75f, 0xfffae7, 0xf0bc8a, 0, 0);
                Oval(x - r * .3f, y - r * .2f, 3, 2, 0xffffff);
            }, .055f, 11);
        }
        Fit(.68f, () =>
        {
            Oval(0, -115, 16, 16, Oak, Ink, 3);
            Oval(0, -115, 12, 12, 0xffcd4c, 0xf69836, 2);
            Line(Oak, 2.6f, -12, -115, 12, -115);
            Line(Oak, 2.6f, 0, -127, 0, -103);
        });
        for (int side = -1; side <= 1; side += 2)
            Fit(side == -1 ? .75f : .81f, () =>
            {
                Frond(82 * side, -19, 16 * side, -53, 0x4a9447);
                Frond(85 * side, -14, 39 * side, -26, 0x90bc4a);
                Frond(70 * side, -17, -5 * side, -35, 0x739b38);
                MossTuft(91 * side, -12, 22);
                MossTuft(67 * side, -13, 17);
                for (int i = 0; i < 3; i++)
                {
                    int x = side * (78 + i * 11);
                    Oval(x, -21 - 7 * (i % 2), 5, 5, 0xff8551, 0x8f402f, 1.8f);
                    Oval(x - 1, -22 - 7 * (i % 2), 2, 2, Cream);
                }
            }, .09f, 20, 5 * side);
        Fit(.86f, () =>
        {
            Oval(0, -6, 63, 11, 0x345838, Pine, 3);
            Oval(0, -9, 60, 10, 0x94bf50);
            for (int i = -4; i <= 4; i++) Leaf(i * 11, -7, (i + 1) * 11, -12, 3.6f, 0xd4e469);
        });
        Fit(.92f, () =>
        {
            Frond(20, -210, 17, -20, 0xa0ce3c);
            Frond(20, -210, -15, -14, 0x7bb742);
            MossTuft(22, -208, 12);
        }, .08f, 4);
    }

    private void TreeHollow()
    {
        if (Ambient)
        {
            var saved = g.Save();
            g.TranslateTransform(89, -139);
            g.RotateTransform(8 * Sin(Time * 1.7f) - 24 * Guest.Brush);
            Line(Ink, 4, 0, 0, 0, 19);
            Line(Brass, 1.4f, 0, 0, 0, 19);
            Oval(0, 0, 3, 3, Brass, Ink, 1.8f);
            Oval(0, 29, 10, 14, Honey, Ink, 2.8f);
            Oval(-4, 30, 2, 5, Cream);
            Block(-13, 15, 26, 12, 6, Oak, Ink, 2);
            Line(Brass, 2, -7, 19, 5, 19);
            g.Restore(saved);
            if (Guest.Inside > 0)
            {
                // A seed on the lowest bracket fungus by the doorway.
                float x = -49 - 27 * Guest.Inside, y = -39 - 14 * Guest.Inside - 12 * Guest.Brush;
                Cabochon(x, y, 7, 9, Cream, Honey, Oak, 2);
                Line(Oak, 1.6f, x, y + 5, x - 1, y - 6);
            }
            for (int j = 0; j < 2; j++)
            {
                float t = Time * .18f + j * .5f;
                t -= Floor(t);
                float x = -103 + 12 * Sin(8 * t), y = -139 + 116 * t;
                float size = Sin(t * PI);
                if (size > .03f)
                    Leaf(x, y, x + 16 * size, y - (6 - 6 * Sin(13 * t)) * size, 6 * size, 0xffbc57);
            }
            return;
        }

        Oval(0, 0, 125, 13, Ink, alpha: 67);
        Fit(0, () =>
        {
            using var root = new GraphicsPath();
            root.AddBezier(-122, 0, -79, -72, 63, -46, 118, -6);
            root.AddBezier(118, -6, 112, 8, 47, -10, 16, 1);
            root.AddBezier(16, 1, -58, 0, -111, 9, -122, 0);
            Wash(root, 0x9a5032, 0x603133);
        }, .12f);
        Fit(.08f, () =>
        {
            using var trunk = new GraphicsPath();
            trunk.AddBezier(-87, -6, -64, -54, -81, -104, -66, -169);
            trunk.AddBezier(-66, -169, -37, -189, 12, -179, 46, -149);
            trunk.AddBezier(46, -149, 60, -85, 83, -54, 89, -6);
            trunk.AddLine(89, -6, -87, -6);
            Wash(trunk, 0xd28d4b, 0x813e30, Ink, 4);
            for (int i = -3; i <= 2; i++)
            {
                int x = 19 * i;
                g.DrawBezier(Stroke(0x6d3929, 4), x, -156 + i * 3, x - 22, -100, x + 14, -77, x + 20, -12);
                g.DrawBezier(Stroke(0xffbe70, 2.4f, 150), x + 5, -150 + i * 3, x - 14, -100, x + 20, -77, x + 24, -12);
            }
        }, .17f, 36);
        Fit(.24f, () =>
        {
            var saved = g.Save();
            g.TranslateTransform(-10, -161);
            g.RotateTransform(9);
            Oval(0, 0, 57, 19, 0xf9c47c, Ink, 4);
            for (int j = 1; j <= 3; j++) g.DrawEllipse(Stroke(0xb96d41, 2.5f), -14 * j, -4 * j, 28 * j, 8 * j);
            Line(Oak, 2, -51, 6, -26, 3);
            Line(Oak, 2, 34, -12, 21, -6);
            g.Restore(saved);
        }, .1f, 18);
        Fit(.33f, () =>
        {
            // An unsawn bough and a short broken spur on the opposite side.
            using var branch = new GraphicsPath();
            branch.AddBezier(34, -91, 82, -97, 98, -135, 103, -178);
            branch.AddLine(103, -178, 93, -181);
            branch.AddBezier(93, -181, 93, -152, 67, -131, 29, -130);
            Wash(branch, 0xcd894e, 0x81402b);
            g.DrawBezier(Stroke(0xffbe59, 3), 48, -122, 68, -123, 82, -137, 89, -143);
            Line(Ink, 23, -58, -98, -99, -131);
            Line(0xb06f3b, 17, -58, -98, -99, -131);
            Oval(-101, -133, 10, 10, 0xffc878, Ink, 2.6f);
            Oval(-101, -133, 5, 5, 0xc47a42);
        }, .12f, 30, 7);
        Fit(.43f, () =>
        {
            using var hole = new GraphicsPath();
            hole.AddBezier(-54, -10, -71, -163, 54, -161, 53, -14);
            hole.AddBezier(53, -14, 21, -8, -24, -2, -54, -10);
            g.DrawPath(Stroke(0x552726, 21), hole);
            g.DrawPath(Stroke(0xf7b761, 14), hole);
            g.DrawPath(Stroke(0xa35635, 7), hole);
            Wash(hole, 0x2a202b, 0x733c2e);
            var saved = g.Save();
            g.SetClip(hole);
            Hollow(1, -59, 57, 74, 0x1c1220, 0x875237);
            g.DrawPath(Stroke(0x150a18, 23, 145), hole);
            g.Restore(saved);
            g.DrawBezier(Stroke(0xffda82, 3), -63, -71, -56, -95, -35, -125, -21, -124);
        }, .11f, 21);
        Fit(.54f, () =>
        {
            Frond(97, -178, -19, -40, 0x84ac3b);
            Frond(100, -178, 28, -24, 0xb8cd51);
            Frond(87, -146, 45, -16, 0x6aa04c);
            Frond(-99, -133, -28, -20, 0xb5ca48);
            Frond(-98, -133, -7, -31, 0x5b923f);
            Frond(-115, -19, 3, -44, 0x629641);
        }, .13f, 12);
        Fit(.65f, () =>
        {
            for (int i = 0; i < 3; i++)
            {
                float x = -77 - (i % 2) * 9, y = -82 + i * 21;
                Oval(x, y + 3, 19, 9, 0xe2a665, Ink, 2.6f);
                Cabochon(x, y - 2, 19, 8, 0xffb853, 0x9c331b, 0xffcb76, 2);
                Oval(x - 6, y - 5, 5, 2, 0xffbc55);
            }
            MossTuft(-51, -152, 14);
            MossTuft(-29, -148, 10);
        });
        Fit(.735f, () =>
        {
            for (int i = -2; i <= 2; i++) MossTuft(i * 46, -12, i == 0 ? 33 : 24);
            for (int j = -5; j <= 5; j++) Leaf(10 * j, 1, 8 * j + 16, -10, 7, j % 2 == 0 ? 0x99be4a : 0x619640);
        }, .09f, 15);
        Fit(.82f, () =>
        {
            Frond(83, -18, 14, -42, 0x4d953f);
            Frond(83, -18, 44, -23, 0x8dae40);
            for (int i = 0; i < 4; i++)
                Oval(68 + 9 * i, -17 - i % 2 * 9, 6, 6, 0xe95549, Ink, 2);
        }, .08f);
        Fit(.91f, () =>
        {
            Poly(0xffa931, Ink, 2.7f, new(-104, -2), new(-102, -20), new(-84, -32),
                new(-66, -17), new(-64, 1));
            Poly(0xffed83, 0xab5f2a, 1.7f, new(-102, -20), new(-84, -32), new(-66, -17));
            Oval(-94, -13, 4, 4, 0xce7227);
            Oval(-81, -6, 5, 4, 0xce7227);
            Oval(-74, -13, 2, 2, 0xce7227);
        }, .09f, 21, -14);
    }
}
