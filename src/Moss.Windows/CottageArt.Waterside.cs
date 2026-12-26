using System.Drawing.Drawing2D;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class CottageArt
{
    private const int SeaInk = 0x203854, Lagoon = 0x27869b, Foam = 0xe1fffa;

    private void Waterside(Species pet)
    {
        if (Ambient)
        {
            switch (pet)
            {
                case Species.Bird or Species.Finch: FallingPetals(pet == Species.Bird); break;
                case Species.Duck: PondSkimmer(); break;
                case Species.Aviator: SailPennant(); break;
                case Species.Penguin: SnowFlurry(); break;
                case Species.Octopus: ReefBubbles(); break;
            }
            return;
        }
        Oval(0, 1, 117, 12, 0x271933, alpha: 39);
        Oval(0, 1, 85, 9, 0x271933, alpha: 57);
        switch (pet)
        {
            case Species.Bird: Birdhouse(); break;
            case Species.Finch: BlossomNest(); break;
            case Species.Duck: ReedPond(); break;
            case Species.Aviator: Sailboat(); break;
            case Species.Penguin: Glacier(); break;
            case Species.Octopus: CoralDen(); break;
        }
    }

    private void WaterCurve(int color, float width, float x, float y, float a, float b,
        float c, float d, float u, float v, int opacity = 255) =>
        g.DrawBezier(Stroke(color, width, opacity), x, y, a, b, c, d, u, v);

    private void Twig(float x, float y, float a, float b, float c, float d, float u, float v, float width)
    {
        WaterCurve(Ink, width + 4, x, y, a, b, c, d, u, v);
        WaterCurve(Oak, width, x, y, a, b, c, d, u, v);
        WaterCurve(0xd1874c, width * .26f, x, y - 2, a, b - 3, c, d - 3, u, v - 2);
    }

    private void Blossom(float x, float y, float r, bool peach)
    {
        for (int i = 0; i < 3; i++)
        {
            float a = i * 2.3f + x;
            float dx = 2.25f * r * Cos(a), dy = 1.62f * r * Sin(a);
            Leaf(x, y, x + dx, y + dy, .74f * r, 0x274933);
            Leaf(x, y, x + .93f * dx, y + .93f * dy, .55f * r, i == 0 ? 0xb1c94b : 0x6da744);
            Line(0xe2ec84, 1.4f, x, y, x + dx * .68f, y + dy * .68f);
        }
        Oval(x, y + 2, r, r, 0x873248);
        for (int i = 0; i < 5; i++)
        {
            float a = i * Tau / 5;
            float px = x + .66f * r * Sin(a), py = y - .66f * r * Cos(a);
            Oval(px, py + .7f, .55f * r, .55f * r, peach ? 0xffb783 : 0xf57ca1, 0x873248, 1.7f);
            Oval(px, py - .9f, .49f * r, .45f * r, peach ? 0xfff2d1 : 0xffc0ce);
        }
        Oval(x, y, .39f * r, .39f * r, 0xffb33c, 0xb55434, 1.6f);
        Oval(x - 1, y - 1.3f, .2f * r, .15f * r, 0xffffbf);
    }

    private void FallingPetals(bool peach)
    {
        if (Still) return;
        for (int i = 0; i < 4; i++)
        {
            float p = Time * .17f + i * .25f;
            p -= Floor(p);
            float x = (i % 2 == 0 ? 1 : -1) * (90 + 17 * Sin(11 * p + i));
            float y = (1 - p) * (peach ? -190 : -133) - 9;
            float r = 4.5f * Sin(PI * p);
            Oval(x, y, r, r * (.52f + .23f * Sin(23 * p)), peach ? 0xffd6b0 : 0xff9fbb);
        }
    }

    private void Birdhouse()
    {
        Fit(0, () => Twig(-113, -1, -99, -54, -126, -147, -97, -190, 17), height: 7);
        Fit(.055f, () => Twig(-105, -164, -89, -221, 38, -191, 109, -211, 12), height: 8);
        Fit(.105f, () =>
        {
            Twig(-110, -65, -115, -119, -79, -141, -72, -163, 6);
            Twig(-97, -189, -101, -175, -86, -174, -72, -163, 5);
            Oval(-109, -32, 4, 8, 0x72382d, 0xd58944, 2);
        });
        for (int s = -1; s <= 1; s += 2)
        {
            Fit(.16f + .03f * s, () =>
            {
                Line(Ink, 6, s * 10, -203, s * 49, -133);
                Line(0xffc16a, 2.6f, s * 10, -203, s * 49, -133);
                Oval(s * 10, -201, 4, 7, Honey, Ink, 2);
            });
        }
        Fit(.245f, () => Beam(-80, -16, 160, 15));
        for (int i = 0; i < 7; i++)
        {
            int x = (i - 3) * 20;
            Fit(.28f + .033f * i, () =>
            {
                float y = -163 + Abs(x) * .7f;
                Block(x - 10, y, 21, -16 - y, 2, i % 2 == 0 ? 0xffc572 : 0xffdc94, Oak, 2);
                Line(0xffedb7, 2.5f, x - 7, y + 2, x - 7, -20);
                WaterCurve(0xd88246, 1.5f, x + 3, -99, x - 6, -77, x + 8, -51, x + 2, -26);
            });
        }
        Fit(.5f, () =>
        {
            Oval(0, -66, 53, 53, 0x9d4d34, Ink, 3.5f);
            Oval(0, -68, 48, 48, 0xffcf85, Ink, 2);
            using var hole = new GraphicsPath();
            hole.AddEllipse(-44, -112, 88, 88);
            Wash(hole, 0x2a1b32, 0x854335, Ink, 3);
            for (int s = -1; s <= 1; s += 2)
                Oval(s * 59, -24, 2.5f, 2.5f, Cream, Oak, 1.6f);
        });
        for (int s = -1; s <= 1; s += 2)
        {
            Fit(.55f + .035f * s, () =>
            {
                Line(Ink, 25, 0, -164, 83 * s, -108);
                Line(0x225971, 19, 0, -164, 83 * s, -108);
            });
            for (int i = 4; i >= 0; i--)
            {
                int x = 17 * i * s, y = -171 + 11 * i;
                Fit(.61f + .024f * (4 - i), () =>
                {
                    Line(SeaInk, 19, x, y, x + 17 * s, y + 12);
                    Line(i % 2 == 0 ? 0x50b7c8 : 0x3095b3, 14, x, y, x + 17 * s, y + 12);
                    Line(0x9fece7, 3, x, y - 4, x + 15 * s, y + 6);
                });
            }
        }
        Fit(.74f, () =>
        {
            Oval(0, -135, 12, 12, 0xf89639, Oak, 2.5f);
            Star(0, -135, 9, Cream);
            Line(Ink, 12, -23, -8, 23, -8);
            Line(0xf5a456, 7, -23, -9, 23, -9);
        });
        Fit(.79f, () => Blossom(-96, -179, 15, true));
        Fit(.835f, () => Blossom(93, -203, 14, true), height: 5);
        Fit(.875f, () => Blossom(61, -193, 9, true), height: 7);
        Fit(.92f, () =>
        {
            for (int i = -2; i <= 2; i++)
                Leaf(-112, 4, -112 + 11 * i, -28 + 4 * i * i, 7, i % 2 == 0 ? 0x528742 : 0x88b542);
            Blossom(-106, -43, 11, true);
        });
    }

    private void BlossomNest()
    {
        Fit(0, () => Twig(-112, -3, -63, -8, 44, -8, 111, -46, 13));
        Fit(.06f, () => Twig(-48, -12, -113, -49, -75, -98, -108, -148, 12));
        Fit(.105f, () => Twig(-88, -88, -90, -133, -38, -136, -33, -172, 6));
        Fit(.15f, () => Twig(58, -19, 121, -50, 67, -98, 103, -122, 9));
        Fit(.185f, () => Twig(92, -61, 83, -94, 48, -96, 56, -126, 5));
        for (int i = 0; i < 6; i++)
        {
            int s = i % 2 == 0 ? -1 : 1;
            float x = s * (66 + i * 6);
            Fit(.22f + i * .027f, () =>
            {
                Leaf(44 * s, -30, x, -78 - i * 5, 12 + i, i % 2 == 0 ? 0x467d45 : 0x78a749);
                Line(0xc0da68, 2, 44 * s, -30, x - 4 * s, -69 - i * 5, 169);
            });
        }
        Fit(.37f, () =>
        {
            using var bowl = new GraphicsPath();
            bowl.AddBezier(-93, -56, -80, 24, 74, 24, 93, -56);
            bowl.CloseFigure();
            Wash(bowl, 0xf4ad52, 0x90412d, Ink, 4);
            Oval(0, -54, 93, 22, 0xf0b75e, Ink, 4);
            Oval(0, -53, 81, 15, 0x773a2c, Oak, 3);
        });
        Fit(.425f, () =>
        {
            Oval(-62, -57, 12, 16, 0x80d4c4, Ink, 2.6f);
            Oval(-63, -61, 3, 4, Foam);
            Oval(-55, -55, 1.9f, 2, 0x348576);
        });
        // Interleaved willow strips, lifted here and there by a lighter straw.
        for (int i = 0; i < 6; i++)
        {
            float w = 49 + i * 9, y = -9 - i * 9.5f;
            Fit(.45f + i * .041f, () =>
            {
                float slope = i % 2 == 0 ? 5 : -5;
                WaterCurve(0x693029, 12, -w, y - slope, -.48f * w, y + 10, .58f * w, y + 10, w, y + slope);
                WaterCurve(i % 2 == 0 ? 0xd28640 : 0xeab65c, 8, -w, y - slope, -.48f * w, y + 10, .58f * w, y + 10, w, y + slope);
                WaterCurve(Cream, 1.8f, -w, y - slope - 2, -.5f * w, y + 8, .38f * w, y + 8, w, y + slope - 2);
                for (int j = -2; j <= 2; j++)
                {
                    float x = (j + slope * .05f) * w * .37f;
                    Line(Oak, 4.5f, x, y + 1, x + slope, y + 10);
                    Line(0xffcf74, 2, x - 1, y + 1, x + slope - 1, y + 9);
                }
            });
        }
        Fit(.69f, () => Blossom(-94, -147, 17, false));
        Fit(.735f, () => Blossom(-57, -142, 14, false));
        Fit(.765f, () => Blossom(-31, -171, 12, false));
        Fit(.8f, () => Blossom(92, -115, 16, false));
        Fit(.84f, () => Blossom(56, -126, 11, false));
        Fit(.88f, () =>
        {
            WaterCurve(Oak, 4, -105, -44, -79, -50, -82, -21, -33, -16);
            WaterCurve(0xf4c05b, 2, -105, -45, -79, -51, -82, -22, -33, -17);
            WaterCurve(Oak, 4, 109, -65, 80, -49, 77, -38, 38, -35);
            Blossom(-85, -71, 12, false);
        });
        Fit(.92f, () => Blossom(81, -48, 15, false));
    }

    private void Shallows(bool pond)
    {
        float depth = pond ? 69 : 28;
        Fit(0, () =>
        {
            using var water = new GraphicsPath();
            water.AddEllipse(-132, 10 - depth, 264, depth);
            Wash(water, pond ? 0x238894 : 0x2b77a1, 0x87e0d9, SeaInk, 3);
            g.DrawArc(Stroke(Foam, 2.5f), -125, 14 - depth, 250, depth - 7, 12, 153);
            Oval(0, -9, 85, 12, 0x11566d, alpha: 100);
        }, height: 4);
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0 ? 1 : -1) * (89 + i * 6);
            Fit(.025f * i, () => Line(Foam, 2.4f, x - 8, -4 - i * 2, x + 7, -4 - i * 2, 199), height: 7);
        }
    }

    private void Ripples()
    {
        for (int i = 0; i < 3; i++)
        {
            float u = Time * .42f + i / 3f;
            u -= Floor(u);
            float x = (i == 0 ? 93 : i == 1 ? -103 : 63), y = i == 2 ? 5 : -1;
            Line(Foam, 1.9f, x - 12 * u, y - 2 * u, x + 10 * u, y - 2 * u, (int)(247 * Sin(PI * u)));
        }
    }

    private void ReedPond()
    {
        Shallows(true);
        for (int i = 0; i < 5; i++)
        {
            int side = i < 3 ? -1 : 1;
            int x = side * (i < 3 ? 65 + i * 21 : 79 + (i - 3) * 26);
            float y = -139 + (i % 2 == 1 ? -18 : 16) + i * 6;
            Fit(.1f + i * .045f, () =>
            {
                float tip = x + (i % 2 == 1 ? -4 : 4);
                WaterCurve(0x254f36, 5.5f, x, -26, x + 5, -60, tip, y + 35, tip, y - 9);
                Line(0x9fbe4b, 2, x - 1, -37, tip - 1, y - 8);
                Block(tip - 6, y, 12, 37, 6, 0xae5735, Ink, 2.8f);
                Line(0xe6a051, 3.3f, tip - 2, y + 6, tip - 2, y + 22);
                for (int j = 0; j < 3; j++)
                {
                    float dx = (j - 1) * 22 + 4, dy = -77 + 22 * Cos(i + 4 * j);
                    Leaf(x, -22, x + dx, dy, 8, 0x21503f);
                    Leaf(x, -25, x + dx * .97f, dy + 5, 5.4f, j == 1 ? 0x96c346 : 0x4b9d55);
                }
            });
        }
        Fit(.34f, () =>
        {
            Oval(0, -26, 83, 30, 0x686b2b, 0x423723, 3);
            Oval(0, -33, 74, 21, 0xd49541, Oak, 3);
            Oval(0, -34, 61, 13, Oak);
        });
        // Fan rushes around the hollow, then tuck the softer straw into them.
        for (int i = 0; i < 11; i++)
        {
            float x = (i - 5) * 12, rise = .004f * x * x;
            Fit(.4f + i * .025f, () =>
            {
                float end = x * 1.22f + 12 * Sin(i * 4), top = -26 - rise - 5 * Sin(i);
                Leaf(x, -5 - rise, end, top, 14, 0x795429);
                Leaf(x, -7 - rise, end, top + 2, 11, i % 3 == 1 ? 0x9abc4d : 0xe0a84a);
                Line(0xffdf7d, 1.8f, x, -8 - rise, end, top + 6);
            });
        }
        for (int i = 0; i < 3; i++)
        {
            float y = -5 - i * 4;
            Fit(.68f + i * .04f, () =>
            {
                WaterCurve(0x75462c, 5.5f, -68, y - 18, -44, y + 9, 53, y + 4, 70, y - 15);
                WaterCurve(0xffcb66, 2.6f, -68, y - 18, -44, y + 9, 53, y + 4, 70, y - 15);
            });
        }
        Fit(.805f, () => WaterLily(-95, -16, false));
        Fit(.87f, () => WaterLily(94, -24, true));
        Fit(.92f, () =>
        {
            Oval(-69, -5, 14, 5, 0x88bf50, 0x295736, 2);
            Line(0xd2ec6f, 1.7f, -73, -5, -61, -6);
        });
    }

    private void WaterLily(float x, float y, bool pink)
    {
        Oval(x, y + 4, 26, 10, 0x235862, alpha: 132);
        g.FillPie(Fill(0x2a603f), x - 27, y - 10, 54, 20, 42, 332);
        g.FillPie(Fill(0x79b847), x - 25, y - 9, 50, 16, 42, 332);
        g.DrawArc(Stroke(0xcae567, 2), x - 21, y - 6, 42, 12, 63, 108);
        for (int i = -2; i <= 2; i++)
        {
            float end = x + i * 10, top = y - 25 + Abs(i) * 7;
            Leaf(x, y, end, top, 9, pink ? 0xcf4c79 : 0xf5ae6c);
            Leaf(x, y - 2, end - i, top + 1, 6.7f, pink ? 0xffced9 : 0xfffbe0);
        }
        Oval(x, y - 5, 6, 3.5f, 0xffc734, 0xc67e37, 1.4f);
    }

    private void PondSkimmer()
    {
        Ripples();
        float x = 25 + 26 * Sin(Time * 1.3f), y = -135 + 7 * Cos(Time * 2.8f);
        float wing = 5 * Sin(17 * Time);
        for (int s = -1; s <= 1; s += 2)
        {
            Leaf(x, y, x + s * 23, y - 11 + wing, 6, SeaInk);
            Leaf(x, y, x + s * 22, y - 10 + wing, 4.2f, 0xb2fbff);
            Leaf(x, y, x + s * 17, y + 6 - wing, 4.2f, 0x6cdad6);
        }
        Line(SeaInk, 5, x, y - 3, x - 4, y + 13);
        Line(0x48c9c0, 2.4f, x, y - 5, x - 3, y + 10);
        Oval(x, y - 4, 4, 3.6f, 0x5fe8e0, SeaInk, 2.3f);
    }

    private void Sailboat()
    {
        Shallows(false);
        Fit(.09f, () =>
        {
            using var hull = new GraphicsPath();
            hull.AddBezier(-105, -58, -50, -42, 64, -44, 113, -65);
            hull.AddBezier(113, -65, 96, -8, 62, -5, 56, -4);
            hull.AddLine(56, -4, -65, -4);
            hull.AddBezier(-65, -4, -85, -9, -99, -24, -105, -58);
            Wash(hull, 0x4287a5, 0x233c62, SeaInk, 4);
            WaterCurve(0xe35b3d, 8, -84, -23, -38, -10, 27, -9, 86, -25);
            WaterCurve(Cream, 3, -83, -29, -38, -16, 35, -15, 89, -32);
        });
        Fit(.19f, () =>
        {
            Line(Ink, 12, -50, -53, -50, -203);
            Line(0xb6713f, 7.4f, -50, -53, -50, -203);
            Line(0xffcd72, 2, -52, -54, -52, -203);
            Line(SeaInk, 2.6f, -50, -175, 108, -59);
            Line(SeaInk, 2.6f, -50, -175, -101, -58);
        });
        Fit(.27f, () =>
        {
            using var jib = new GraphicsPath();
            jib.AddBezier(-59, -149, -63, -119, -65, -87, -58, -72);
            jib.AddLine(-58, -72, -105, -76);
            jib.CloseFigure();
            Wash(jib, 0xffbd61, 0xdc4a3e, Ink, 3);
            Star(-75, -95, 8, Cream);
            Line(0xffe291, 3, -96, -81, -70, -80);
        });
        Fit(.37f, () =>
        {
            using var sail = new GraphicsPath();
            sail.AddBezier(-41, -177, -4, -151, 66, -115, 91, -81);
            sail.AddBezier(91, -81, 61, -69, -4, -66, -42, -72);
            sail.AddBezier(-42, -72, -30, -100, -29, -138, -41, -177);
            Wash(sail, 0xfffcdf, 0xffdb99, Ink, 3.7f);
            var saved = g.Save();
            g.SetClip(sail);
            WaterCurve(0xeb5a41, 14, -48, -111, -7, -106, 35, -114, 75, -138);
            WaterCurve(0xef7548, 5.5f, -51, -95, -7, -90, 35, -98, 83, -122);
            g.Restore(saved);
            WaterCurve(0xcb783d, 2, -24, -155, -11, -124, 21, -101, 39, -77);
            Line(0xfff4ca, 3, -31, -78, 8, -78);
        });
        Fit(.48f, () =>
        {
            Beam(-55, -69, 142, 10);
            WaterCurve(Ink, 12, -105, -56, -56, -41, 53, -41, 112, -64);
            WaterCurve(Honey, 7, -105, -56, -56, -41, 53, -41, 112, -64);
            WaterCurve(Cream, 2, -105, -58, -56, -43, 53, -43, 112, -66);
        });
        for (int i = 0; i < 3; i++)
        {
            int x = 28 + i * 22, y = -31 - 2 * i;
            Fit(.54f + .04f * i, () =>
            {
                Oval(x, y, 8, 8, 0xffc665, SeaInk, 2.5f);
                Oval(x, y, 5, 5, 0x1d475d);
                Line(0x9ef5ec, 2, x - 2, y, x + 1, y - 3);
            });
        }
        Fit(.69f, () =>
        {
            Oval(-68, -44, 19, 19, 0xe74d42, Ink, 3);
            for (int i = 0; i < 4; i++)
                g.DrawArc(Stroke(0xfff6d7, 8), -82, -58, 28, 28, 23 + 90 * i, 33);
            Oval(-68, -44, 8, 8, 0x34465b, Ink, 2.4f);
        });
        Fit(.76f, () =>
        {
            WaterCurve(Ink, 5, 104, -60, 126, -62, 104, -38, 120, -26);
            WaterCurve(Cream, 2.4f, 104, -60, 126, -62, 104, -38, 120, -26);
            Block(111, -37, 16, 36, 4, 0xbb693c, Ink, 3);
            Oval(119, -37, 8, 4, 0xffcc80, Ink, 2);
            for (int i = 0; i < 3; i++) Line(Cream, 3.3f, 110, -29 + 4 * i, 127, -27 + 4 * i);
        });
        Fit(.84f, () => Oval(-50, -205, 6, 6, 0xffc43c, Ink, 2.5f), height: 8);
        Fit(.92f, () => Star(-51, -206, 4, Cream), height: 8);
    }

    private void SailPennant()
    {
        Ripples();
        float wave = 4 * Sin(3.2f * Time);
        using var pennant = new GraphicsPath();
        pennant.AddBezier(-54, -201, -72, -204 + wave, -81, -191, -102, -196 - wave);
        pennant.AddLine(-102, -196 - wave, -90, -185 - wave);
        pennant.AddLine(-90, -185 - wave, -101, -176 - wave);
        pennant.AddBezier(-101, -176 - wave, -81, -171, -72, -184 + wave, -54, -181);
        pennant.CloseFigure();
        Paint(pennant, 0xee5038, Ink, 2.6f);
        Star(-69, -190 + wave * .4f, 7, Cream);
    }

    private void Glacier()
    {
        Shallows(false);
        Fit(.08f, () =>
        {
            Poly(0x52b7dd, SeaInk, 3.5f, new(-121, -29), new(-81, -52), new(102, -44),
                new(121, -27), new(113, -5), new(45, 7), new(-58, 5), new(-110, -6));
            Poly(0x3783b9, SeaInk, 2, new(-121, -29), new(-54, -13), new(-58, 5), new(-110, -6));
            Poly(0x97ebfa, SeaInk, 2, new(40, -11), new(118, -28), new(112, -6), new(45, 7));
            Poly(0xe0ffff, SeaInk, 3, new(-121, -29), new(-71, -58), new(70, -55),
                new(121, -27), new(41, -10), new(-54, -13));
            Line(0xffffff, 3.6f, -87, -19, -56, -12);
            Line(0x276a9e, 2, -22, -8, -29, -4);
        });
        Fit(.17f, () => IceSpire(-80, -141, 36), height: 22);
        Fit(.255f, () => IceSpire(65, -179, 37), height: 23);
        Fit(.34f, () => IceSpire(-24, -195, 52), height: 17);
        Fit(.415f, () =>
        {
            using var shelf = new GraphicsPath();
            shelf.AddPolygon([new PointF(-102, -37), new(-82, -105), new(-27, -141),
                new(52, -132), new(103, -38), new(57, -23), new(-65, -22)]);
            Wash(shelf, 0x9fe8f4, 0x3f81bd, SeaInk, 4);
            using var arch = new GraphicsPath();
            arch.AddBezier(-60, -25, -55, -147, 57, -136, 60, -25);
            arch.CloseFigure();
            Wash(arch, 0x192a61, 0x2c86ad, 0x274b81, 5);
            Oval(0, -24, 61, 11, 0x206092);
        });
        for (int s = -1; s <= 1; s += 2)
        {
            Fit(.53f + s * .045f, () =>
            {
                Poly(0x75d7ea, SeaInk, 2.6f, new(s * 61, -24), new(s * 57, -69),
                    new(s * 79, -99), new(s * 104, -36), new(s * 84, -27));
                Poly(0xc5f9ff, 0, 0, new(s * 60, -65), new(s * 79, -95),
                    new(s * 72, -49), new(s * 62, -28));
                Line(Foam, 3.4f, s * 75, -73, s * 70, -59);
            });
        }
        Fit(.61f, () =>
        {
            using var cap = new GraphicsPath();
            cap.AddBezier(-87, -95, -75, -137, -29, -147, 18, -141);
            cap.AddBezier(18, -141, 60, -144, 86, -111, 87, -94);
            cap.AddBezier(87, -94, 83, -75, 60, -82, 50, -102);
            cap.AddBezier(50, -102, 9, -123, -21, -115, -54, -101);
            cap.AddBezier(-54, -101, -67, -82, -87, -82, -87, -95);
            Wash(cap, 0xffffff, 0xc4f4ff, SeaInk, 3.3f);
            WaterCurve(0xffffff, 5, -68, -107, -43, -139, 14, -134, 45, -127);
        });
        for (int i = 0; i < 5; i++)
        {
            float x = (i - 2) * 21, y = -114 + Abs(x) * .23f;
            Fit(.66f + .035f * i, () =>
                Poly(0xb4fbff, 0x36729e, 2, new(x - 5, y), new(x + 4, y), new(x - 1, y + 14 + 7 * (i % 2))));
        }
        Fit(.85f, () =>
        {
            Oval(-87, -26, 22, 10, 0xcff6ff, SeaInk, 2.6f);
            Oval(-87, -29, 16, 6, 0xffffff);
            Oval(82, -24, 15, 9, Foam, SeaInk, 2.5f);
        });
        Fit(.915f, () =>
        {
            Star(73, -91, 10, 0xffffff);
            Star(-41, -154, 7, 0xffffff);
            Star(52, -123, 4, 0xffffff);
        });
    }

    private void IceSpire(float x, float y, float w)
    {
        Poly(0x73cfe8, SeaInk, 3.5f, new(x - w, -46), new(x - .5f * w, y + 15),
            new(x + .1f * w, y), new(x + .6f * w, y + 7), new(x + w, -47));
        Poly(0x448bc1, 0, 0, new(x, -48), new(x + .1f * w, y + 1),
            new(x + .55f * w, y + 8), new(x + w - 3, -49));
        Poly(0xf5ffff, 0, 0, new(x - .58f * w, y + 45), new(x - .46f * w, y + 16),
            new(x + .1f * w, y + 2), new(x + .55f * w, y + 8), new(x + .55f * w, y + 31),
            new(x + .18f * w, y + 21), new(x - .11f * w, y + 37), new(x - .24f * w, y + 26));
        Line(0xc6f9ff, 2.6f, x - .33f * w, y + 41, x - .48f * w, y + 69);
    }

    private void SnowFlurry()
    {
        for (int i = 0; i < 13; i++)
        {
            float p = Time * .15f + .618f * i;
            p -= Floor(p);
            float x = 105 * Sin(i * 4.81f) + 8 * Sin(9 * p + i), y = -225 + 137 * p;
            float r = Sin(PI * p);
            if (i % 4 == 0) Star(x, y, 7 * r, 0xffffff);
            else Oval(x, y, 2.6f * r, 2.6f * r, Foam);
        }
        Star(-77, -78, 5 + 3 * Sin(3 * Time), Foam);
        Ripples();
    }

    private void CoralDen()
    {
        Fit(0, () =>
        {
            Oval(0, -12, 129, 22, 0xb96f60, Ink, 3);
            Oval(0, -17, 128, 21, 0xffca80, Ink, 3);
            for (int i = 0; i < 22; i++)
                Oval(109 * Cos(i * 4.1f), -9 + Sin(i * 2) * 4, 1 + i % 3, 1.5f, i % 2 == 0 ? 0xbe715a : Cream);
        }, height: 5);
        for (int i = 0; i < 6; i++)
        {
            float x = (i % 2 == 0 ? -1 : 1) * (52 + i * 10), y = -179 + i * 12;
            Fit(.045f + i * .03f, () =>
            {
                using var weed = new GraphicsPath();
                weed.AddBezier(x, -27, x - 42, -94, x + 24, y + 44, x - 12, y);
                weed.AddBezier(x - 12, y, x + 54, y + 41, x - 13, -87, x + 19, -27);
                Wash(weed, i % 3 == 0 ? 0x9be452 : 0x49d5ae, 0x147477, SeaInk, 3);
                WaterCurve(0xc0ef9f, 2, x + 9, -32, x - 25, -99, x + 26, y + 42, x - 5, y + 10);
            });
        }
        Fit(.24f, () =>
        {
            using var cave = new GraphicsPath();
            cave.AddBezier(-98, -21, -89, -169, 72, -173, 100, -21);
            cave.CloseFigure();
            Wash(cave, 0x322959, 0x167a90, SeaInk, 4);
            Glow(4, -46, 67, 47, 0x53ffdf, 120);
            Oval(0, -20, 62, 12, 0x239494);
        });
        for (int i = 0; i < 7; i++)
        {
            float a = (i % 2 == 0 ? 1 : -1) * (3 - i / 2) * PI / 6;
            float x = 81 * Sin(a), y = -28 - 87 * Cos(a);
            Fit(.275f + i * .046f, () =>
            {
                Oval(x, y, 28, 25, 0x574579, SeaInk, 3.2f);
                Oval(x - 2, y - 6, 24, 17, i % 2 == 0 ? 0x8266a7 : 0x7161a1);
                Oval(x - 9, y - 13, 8, 3, 0xbda6d7, alpha: 180);
                Oval(x + 12, y + 6, 4, 2.8f, 0x503974);
                Oval(x + 6, y + 1, 2, 2, 0x554183);
            });
        }
        Fit(.59f, () => SeaFan(-97, -25, -1));
        Fit(.65f, () => SeaFan(92, -27, 1));
        Fit(.715f, () =>
        {
            SeaFan(10, -127, -1);
            Leaf(-2, -131, -42, -158, 12, 0x42c5a1);
            Leaf(-3, -130, -16, -162, 9, 0x78e1b1);
            Leaf(14, -130, 41, -153, 9, 0x2c977a);
            for (int i = 0; i < 5; i++)
            {
                float x = i * 10 - 17, y = -133 + 4 * Cos(i * 4);
                Oval(x, y, 6, 6, 0xf0b6ca, 0x663e6b, 2);
                Oval(x - 1, y - 1.5f, 3.8f, 3.5f, 0xfff2df);
            }
        });
        for (int j = 0; j < 3; j++)
        {
            float x = 70 + j * 16, y = j == 1 ? -62 : -43 + j * 3;
            Fit(.76f + j * .035f, () =>
            {
                Line(Ink, 18, x, -20, x + 3, y);
                Line(0xff9850, 13, x, -20, x + 3, y);
                Line(0xffcf6d, 3, x - 2, -21, x, y + 7);
                Oval(x + 3, y, 9, 5.5f, 0x982d54, 0xffdb76, 3.7f);
            });
        }
        Fit(.87f, () =>
        {
            for (int i = -3; i <= 3; i++)
                Leaf(-85, -16, -85 + i * 9, -51 + i * i * 2, 10, i % 2 == 0 ? 0x4ba497 : 0x9cd24e);
        });
        Fit(.92f, () =>
        {
            var points = new PointF[10];
            for (int i = 0; i < points.Length; i++)
            {
                float a = i * PI / 5 + .25f, r = i % 2 == 0 ? 18 : 8;
                points[i] = new(-75 + Sin(a) * r, -22 - Cos(a) * r);
            }
            Poly(0xff8a41, 0x963943, 2.8f, points);
            Star(-75, -22, 6, 0xffeda0);
        });
    }

    private void SeaFan(float x, float y, int s)
    {
        for (int layer = 0; layer < 2; layer++)
        {
            int color = layer == 0 ? 0x863556 : 0xff6370;
            float w = layer == 0 ? 13 : 8;
            WaterCurve(color, w, x, y, x - 21 * s, y - 29, x + 7 * s, y - 42, x + 1 * s, y - 69);
            WaterCurve(color, w, x - 7 * s, y - 19, x + 6 * s, y - 29, x + 22 * s, y - 9, x + 24 * s, y - 42);
            WaterCurve(color, w, x, y - 46, x - 13 * s, y - 46, x - 21 * s, y - 48, x - 21 * s, y - 58);
            Line(color, w - 2, x + 1 * s, y - 48, x + 15 * s, y - 56);
        }
        Line(0xffb19a, 3, x + s, y - 68, x + 2 * s, y - 61);
        Oval(x + 24 * s, y - 42, 2.5f, 2.5f, 0xffd099);
    }

    private void ReefBubbles()
    {
        for (int i = 0; i < 8; i++)
        {
            float p = Time * .19f + i * .125f;
            p -= Floor(p);
            float x = (i % 2 == 0 ? -1 : 1) * (82 + 22 * Sin(9 * p + i));
            float y = -48 - 169 * p;
            float r = (4 + i % 3 * 2) * Sin(PI * p);
            if (r < .8f) continue;
            Oval(x, y, r, r, 0x7ff7ff, alpha: 90);
            g.DrawEllipse(Stroke(0xaef7ff, 1.7f), x - r, y - r, 2 * r, 2 * r);
            Oval(x - .34f * r, y - .35f * r, .24f * r, .21f * r, Foam);
        }
        Star(-28, -122, 4 + 2 * Sin(Time * 2), 0x9df9ea);
    }
}
