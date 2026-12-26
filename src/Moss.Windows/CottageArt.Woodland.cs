using System.Drawing.Drawing2D;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class CottageArt
{
    private void Woodland(Species pet)
    {
        if (!Ambient)
        {
            Oval(0, 0, 133, 13, 0x261927, alpha: 42);
            Oval(0, -1, 118, 11, 0x261927, alpha: 77);
        }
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
        for (int i = 0; i < 5; i++)
            Oval(x + r * .63f * Sin(Tau * i / 5), y - r * .63f * Cos(Tau * i / 5), r * .48f, r * .48f, color);
        Oval(x, y, r * .42f, r * .42f, 0xffb530, 0xab6326, 1);
    }

    private void Burrow()
    {
        if (Ambient)
        {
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
            Paint(hill, 0xad633b, 0x542e2a, 4);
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
            Paint(cap, 0x78a236, 0x415128, 3.5f);
            g.DrawBezier(Stroke(0xb8d854, 12), -104, -74, -65, -153, 48, -171, 98, -89);
            for (int j = -4; j <= 4; j++)
            {
                int x = j * 21, y = -125 + j * j * 2;
                Line(0x507f31, 3, x - 5, y - 4, x, y);
                Line(0x507f31, 3, x, y, x + 4, y - 6);
            }
        }, .11f);
        Fit(.33f, () =>
        {
            Oval(0, -59, 71, 63, 0x7c402b, 0x542e25, 3);
            Oval(0, -54, 63, 57, 0xda8c47, 0xf5b865, 4);
            Oval(0, -56, 57, 52, 0x3a2132, 0x602e28, 5);
            Oval(0, -7, 74, 11, 0xd89252, 0x703d2a, 3);
            Oval(0, -8, 55, 6, 0xb1643a);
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
                Paint(root, 0xff832c, 0x883d22, 2.4f);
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
                    Oval(x + 9 * Sin(angle), y - 9 * Cos(angle), 9, 8, 0x398045, 0x264c32, 2);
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
            float x = -89 + 22 * Sin(Time * 1.6f), y = -83 + 17 * Sin(3.1f * Time);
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
            Poly(0x241f34, 0x3b3347, 5, new(-93,-11), new(-70,-118), new(-12,-157), new(72,-107), new(94,-7));
            Oval(0, -18, 81, 22, 0x503747);
            Oval(0, -8, 77, 13, 0x95705c, Ink, 3);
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
                Poly(0x727386, 0x322c40, 3.8f, new(-34,7), new(-27,-23), new(4,-32),
                    new(29,-18), new(35,20), new(7,28), new(-29,23));
                Poly(0xb3b7be, 0, 0, new(-31,5), new(-25,-21), new(4,-30), new(27,-17), new(3,-14), new(-11,2));
                Poly(0x49485e, 0, 0, new(-23,21), new(10,11), new(27,-15), new(32,19), new(8,26));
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
            for (int i = 0; i < 5; i++)
            {
                float t = Time * 1.45f + i * 2.4f;
                float x = (i % 2 == 0 ? -1 : 1) * (79 + 20 * Sin(t));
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
            Paint(earth, 0x9b4e2c, Ink, 4);
            using var den = new GraphicsPath();
            den.AddBezier(-56, -8, -67, -117, 50, -166, 63, -9);
            den.CloseFigure();
            using var shade = new LinearGradientBrush(new PointF(0, -110), new PointF(0, -6),
                Rgb(0x25152a), Rgb(0x783325));
            g.DrawPath(Stroke(0xc57539, 16), den);
            g.FillPath(shade, den);
            g.DrawPath(Stroke(0x54252a, 5), den);
            Oval(0, -11, 73, 14, 0xb06632, 0x5c3421, 3);
            Oval(-5, -13, 56, 8, 0x74382b);
        }, .13f);

        // A fallen trunk spans the opening. Its branching roots clasp the bank.
        Fit(.19f, () =>
        {
            Line(0x47212a, 52, -84, -104, 57, -156);
            Line(0x87432a, 44, -84, -104, 57, -156);
            Line(0xb96931, 12, -87, -114, 57, -169);
            Line(0x53282a, 4, -60, -102, 29, -135);
            Line(0xeb9349, 3, -61, -119, -24, -133);
            Oval(-88, -104, 24, 29, 0xe99e50, Ink, 4);
            for (int j = 3; j >= 1; j--)
                Oval(-89, -104, j * 5, j * 7, 0xffc56d, 0xa5572f, 2);
            Line(0xa5572f, 2, -107, -114, -97, -110);
            Line(0xa5572f, 2, -80, -93, -75, -82);
        }, .11f);
        for (int i = 0; i < 4; i++)
            Fit(.3f + .074f * i, () =>
            {
                int side = i % 2 == 0 ? 1 : -1;
                float x = side * (i >= 2 ? 74 : 54), y = side == 1 ? -151 : -109;
                float tip = side * (i < 2 ? 91 : i < 4 ? 127 : 108);
                using var root = new GraphicsPath();
                root.AddBezier(x, y, x - side * 7, -53, side * 130, -76, tip, -10);
                root.AddBezier(tip, -10, tip - side * 38, -7, x + side * 8, -46, x - side * 13, -70);
                root.AddBezier(x - side * 13, -70, x - side * 42, -119, x - side * 18, y + 9, x, y);
                Paint(root, 0x8a4328, 0x4d2625, 4);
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
                Oval(x, y, 16, 10, 0x44652f, 0x32462b, 2);
                Oval(x - 3, y - 5, 12, 7, i % 2 == 0 ? 0x8fa832 : 0xb9bc3b);
                Oval(x - 7, y - 7, 3, 2, 0xffdd73);
            });
        for (int i = 0; i < 3; i++)
            Fit(.83f + i * .045f, () =>
            {
                int x = i == 0 ? -98 : i == 1 ? 111 : -76;
                float size = 18 - i * 3, y = -5 - size;
                Oval(x, y, size * .43f, size, 0xffdea4, Ink, 2.6f);
                Oval(x, y - 13, size, size * .72f, 0xda3e25, Ink, 3);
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
            g.RotateTransform(8 * Sin(Time * 2.2f));
            Line(0x783329, 3, 0, 0, 0, 64);
            Line(0xed9c36, 4, 0, 55, 0, 67);
            Block(-10, 12, 20, 41, 4, 0x6b3330, 0x49202b, 2);
            Oval(0, 32, 17, 18, 0xdc3c32, 0x7b2e2b, 3);
            Oval(0, 32, 10, 17, 0xff8339, 0xb4312c, 2);
            Line(0xffc363, 3, 0, 18, 0, 46);
            Glow(0, 32, 25, 23, 0xffb93a, (int)(94 + 28 * Sin(3 * Time)));
            g.Restore(state);
            return;
        }
        Fit(0, () =>
        {
            Oval(0, -5, 120, 13, 0x235246, 0x213f38, 3);
            Oval(-18, -104, 84, 84, 0xffeabd, 0xbe8b56, 3);
            Oval(-21, -141, 26, 26, 0xff9160);
            for (int i = 0; i < 5; i++)
            {
                int x = -58 + i * 28, y = -78 - (i * 41) % 48;
                Oval(x, y + 23, 31, 43, i % 2 == 0 ? 0x79b696 : 0x9acea7);
            }
            Oval(2, -54, 88, 51, 0x398273);
            Line(0xfff2cc, 6, -35, -132, -4, -132);
            Line(0xfff2cc, 4, -10, -126, 21, -126);
            Line(0xbce2b2, 3, -32, -99, 4, -99);
            Line(0xdaf0bb, 4, 5, -94, 25, -94);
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
                    Line(0xc2db68, 4, -4, y + 5, -4, y + 33);
                    Line(0x35764a, 2, 5, y + 7, 5, y + 28);
                    Line(0x254a39, 7, -9, y, 9, y);
                    Line(0xb9d963, 3, -8, y, 8, y);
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
                int x = 96 + i * 5, y = -41 + i * 10;
                Block(-x, y, 2 * x, 12, 5, 0xbf7637, 0x623c2b, 2.5f);
                Line(0xffdf7c, 5, 5 - x, y + 4, x - 5, y + 4);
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
            Oval(0, -11, 66, 12, 0xa33929, 0x5b3928, 3);
            Oval(0, -14, 63, 9, 0xf5b046, 0xffeb85, 2);
        });
    }

    private void AutumnNest()
    {
        if (Ambient)
        {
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
            Oval(0, -18, 118, 28, 0x70432c, 0x4a2926, 4);
            Oval(0, -42, 100, 40, 0x8d4927, Ink, 4);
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
                Oval(87 + j * 7, -128 - 6 * (j % 2), 6, 6, 0xf84d39, 0x722322, 1.7f);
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
            Oval(0, -49, 96, 29, 0xd79142, 0xffc55a, 4);
            Oval(0, -42, 82, 23, 0x673327);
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
            Oval(0, -16, 82, 19, 0xb96027, 0x723424, 3);
            Oval(0, -15, 74, 13, 0xf5bf56);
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
                Oval(x, -12, 10, 14, 0xb95d26, Ink, 2.5f);
                Line(0xffb049, 3, x - 5, -16, x - 3, -7);
                Oval(x, -21, 13, 7, 0x723320, Ink, 2.5f);
                Line(0x652921, 4, x, -26, x + 4, -32);
                for (int j = 0; j < 3; j++)
                {
                    int bx = x + 12 + 8 * j, by = -11 - j % 2 * 11;
                    Oval(bx, by, 6, 6, 0xd73529, 0x872021, 2);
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
        Poly(color, 0x793421, 2.3f, new(0,0), new(-17,-11), new(-10,-12), new(-19,-29),
            new(-8,-25), new(0,-44), new(8,-25), new(18,-30), new(11,-13), new(16,-12));
        Poly(0xffca52, 0, 0, new(-2,-4), new(-12,-10), new(-6,-11), new(-15,-25),
            new(-7,-22), new(0,-39));
        Line(0x9c4821, 2, 0, 3, 0, -30);
        Line(0x9c4821, 1.7f, -10, -20, 0, -11);
        Line(0x9c4821, 1.7f, 10, -20, 0, -11);
        g.Restore(state);
    }
}
