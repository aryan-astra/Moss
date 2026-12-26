using System.Numerics;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    bool anime;

    static Palette ComicPalette(Species species, Coat coat, Palette original)
    {
        // The canary keeps its signature yellow. Swatches still recolor the
        // other residents, including those with a dark mask or a white blaze.
        if (species == Species.Finch || coat != Coat.Natural) return original;
        return species switch
        {
            Species.Cat => new(0xffae60, 0xd25f36, 0xfff3d9, 0x31cab6),
            Species.Bean => new(0x99d164, 0x497659, 0xffedbc, 0x70ba4b),
            Species.Dog => new(0xf7b263, 0x9a503e, 0xfff2d9, 0xf7973b),
            Species.Bird => new(0x71d5f7, 0x428bd8, 0xfff6dd, 0x7e81ef),
            Species.Octopus => new(0xca98ff, 0x8157c7, 0xffcfef, 0xfb72b9),
            Species.Rabbit => new(0xffe5e0, 0xd89398, 0xfffaf2, 0xe66792),
            Species.Penguin => new(0x44598e, 0x282e56, 0xfff9e2, 0x4da5ff),
            Species.Duck => new(0xffdc55, 0xffa139, 0xfff6c6, 0xcb6432),
            Species.Bear => new(0xd68452, 0x874039, 0xffdc9d, 0xff9534),
            Species.Fox => new(0xff8538, 0x593443, 0xfff1d9, 0xffb225),
            Species.Panda => new(0xfff6e5, 0x40344e, 0xfffdf4, 0x4cc3a1),
            Species.BlackCat => new(0x302e50, 0x19182c, 0x51476a, 0xffbf32),
            Species.Aviator => new(0xfffaf0, 0xffd4a2, 0xffffff, 0x13c9cc),
            Species.Mouse => new(0xd99a82, 0x824542, 0xffefd7, 0xe06b44),
            Species.Hedgehog => new(0xce7844, 0x663145, 0xffdfa6, 0x7cc04f),
            _ => original
        };
    }

    int AnimeMarkings(int color, Vector3 normal)
    {
        if (normal.Z < .32f) return color;
        if (normal.Y > .25f)
        {
            float x = normal.X, y = normal.Y - .53f;
            if (pet == Species.BlackCat)
            {
                // A crescent on Soot's brow echoes the charm on the collar.
                if (x * x + y * y < .027f && (x - .061f) * (x - .061f) + (y - .064f) * (y - .064f) > .017f)
                    return 0xffd65e | Shine;
                if (Abs(x - .115f) + .78f * Abs(y - .115f) < .055f) return 0xfff8b8 | Shine;
            }
            else if (pet == Species.Fox)
            {
                float a = Abs(x) - .38f, b = y - .43f * a;
                if (a * a + 3.4f * b * b < .018f || Abs(x) + .37f * Abs(y - .04f) < .099f)
                    return dye.Cream;
            }
            return color;
        }
        float u = (Abs(normal.X) - .62f) / (.215f + .054f * affection);
        float v = (normal.Y + .315f) / (.116f + .071f * affection);
        float blush = 1 - u * u - v * v;
        if (blush <= 0) return color;
        var result = Blend(color, 0xff7380, Min(1, 2.5f * blush) *
            ((pet == Species.BlackCat ? .61f : .78f) + .2f * affection));
        // Diagonal cheek marks are painted on the fur, so they turn with it.
        float stripe = Abs(u - .21f * v);
        return Abs(stripe - .225f) < .087f && Abs(v) < .5f
            ? Blend(result, 0xffe0b8, .7f) : result;
    }

    int CelShade(int i, float d, int pigment, float light, float nz)
    {
        bool gloss = (pigment & Enamel) != 0;
        int color = pigment & 0xffffff;
        bool gold = pet == Species.Finch && (color == dye.Fur || color is CanaryGold or CanaryShade);

        // Give the lit and shaded planes discrete colors. Narrow transitions
        // keep the shadow edge stable as the head rolls through the light.
        float shade = Math.Clamp((.36f - light) * 15, 0, 1);
        float deep = Math.Clamp((-.08f - light) * 12, 0, 1);
        float glint = Math.Clamp((light - .92f) * 23, 0, 1);
        if (gold)
        {
            color = Blend(color, 0xffa913, .63f * shade + .26f * deep);
            color = Blend(color, 0xffef77, .7f * glint);
        }
        else
        {
            // Rose shadows on pale fur, violet on dark coats.
            int under = (color & 0xff00) >= 0xb900 ? 0xa54c80 : 0x3c225f;
            color = Blend(color, under, .20f * shade + .11f * deep);
            color = Blend(color, 0xfff6d6, (gloss ? .3f : .11f) * glint);
        }

        // A contour follows the *near* side of depth breaks. This keeps
        // overlapping paws legible without drawing a seam on every joint.
        int step = Math.Max(1, (int)Round(1.24f * scale));
        if (step > 1)
        {
            int row = i / width, col = i - row * width;
            step = Math.Min(step, Math.Min(Math.Min(row, col), width - 1 - Math.Max(row, col)));
        }
        int dy = step * width;
        float behind = Min(Min(depth[i - step], depth[i + step]), Min(depth[i - dy], depth[i + dy]));
        float line = behind == Far ? .93f : .73f * Math.Clamp((d - behind - 5) / 5, 0, 1);
        if (line > 0) color = Blend(color, gold ? 0xad5412 : 0x321d39, line);
        else if (light > .52f && nz < .49f)
            color = Blend(color, gold ? 0xfff783 : 0xfff2c9, .38f);
        if (shelter > 0)
        {
            float low = Math.Clamp((i / width / scale - 103) / 42, 0, 1);
            color = Blend(color, gold ? 0xce6b19 : 0x37214e, shelter * (.06f + .13f * low));
        }
        return color;
    }
}
