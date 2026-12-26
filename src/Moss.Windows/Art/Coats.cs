using Moss.Core;
using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    enum Mark { None, Head, Body, Haunch, Ear, Foot }
    readonly record struct Palette(int Fur, int Stripe, int Cream, int Iris);

    static Palette Dyes(Species pet, Coat coat)
    {
        const int Milk = 0xfff1d5;
        if (coat != Coat.Natural)
            return coat switch
            {
                Coat.Midnight => new(0x343046, 0x211e33, 0x635971, 0xffcb51),
                Coat.Ginger => new(0xe47833, 0x91362a, 0xffcc89, 0xe7c057),
                Coat.Snow => new(0xf3eade, 0xbfa899, 0xfffaf1, 0x76bbe1),
                Coat.Cocoa => new(0x986047, 0x60342c, 0xffd49f, 0x9cd0aa),
                _ => new(0x94afbc, 0x56687d, 0xf1f4ec, 0xebb657)
            };
        return pet switch
        {
            Species.Cat => new(0xf3a453, 0xb65d32, Milk, 0x76b498),
            Species.Bean => new(0x92aa4a, 0x516526, 0xffebbd, 0x905330),
            Species.Dog => new(0xd89756, 0x80452f, Milk, 0xc28643),
            Species.Bird => new(0x6dbed0, 0x35799e, 0xffefc7, 0x754735),
            Species.Octopus => new(0xb08ad7, 0x7756ad, 0xffcadd, 0x8762b4),
            Species.Rabbit => new(0xe2d3c8, 0xb69e94, 0xfff6e8, 0x995d4c),
            Species.Penguin => new(0x394765, 0x202640, 0xfff6dd, 0x6687a0),
            Species.Duck => new(0xffdb65, 0xeaa632, 0xfff4c4, 0xb2683a),
            Species.Bear => new(0xb8774b, 0x704132, 0xffcf92, 0x9a5a36),
            Species.Fox => new(0xe77b39, 0x60382c, Milk, 0xb3793c),
            Species.Panda => new(0xfff4df, 0x373342, 0xfff9e8, 0x875635),
            Species.BlackCat => new(0x1b1b29, 0x11101a, 0x343343, 0xffc741),
            Species.Aviator => new(0xfffaf1, 0xe7d6c3, 0xfffffb, 0x488d95),
            Species.Finch => new(0xffdd32, 0x45382e, 0xfff4a7, 0xa46029),
            Species.Mouse => new(0xba805f, 0x713f31, 0xffe1bd, 0x9a553c),
            Species.Hedgehog => new(0xa4653e, 0x553228, 0xffd493, 0x96562f),
            _ => throw new ArgumentOutOfRangeException(nameof(pet))
        };
    }

    Palette dye;
    Species pet;

    // Coat coordinates are local to each moving part. Pigment and fine
    // mottling follow the model through turns, blinks and tumbles.
    int Pattern(Vector3 n, int color, Mark mark)
    {
        float x = Abs(n.X), y = n.Y, z = n.Z;
        int u = (int)(n.X * 69 + 117), v = (int)(n.Y * 58 + 113), w = (int)(n.Z * 67 + 102);
        uint hash = unchecked((uint)(u * 374761393 + v * 668265263 + w * 134775813));
        hash = unchecked((hash ^ (hash >> 13)) * 1274126177u);
        float noise = (hash >> 24) / 255f - .5f;
        float edge = noise * .032f;
        float t = 0;
        if (mark == Mark.Head)
        {
            if (pet == Species.Cat)
            {
                float band = Min(x - (.085f - .045f * z), Abs(x - .27f + .06f * z) - (.095f - .052f * z));
                if (y > .27f + x * .47f + edge && band < edge && z > -.56f)
                    color = dye.Stripe;
                if (x > .67f && z > -.3f && z < .61f)
                {
                    float h = y - .32f * x + .42f;
                    if (Min(Abs(h), Abs(h - .195f)) < .1f - .105f * z + edge) color = dye.Stripe;
                }
                // A pair of white cheeks, meeting just below the bridge.
                t = (.14f - y - 1.22f * x + .44f * x * x + edge) * 25;
                t = Max(t, (-y - .37f + .23f * z + .06f * Sin(8 * x) + edge) * 26);
                if (z < 0) t *= Max(0, 1 + z * 5);
            }
            else if (pet == Species.Panda && z > 0)
            {
                float a = x - .405f + .28f * y, b = y + .045f;
                color = Blend(color, dye.Stripe, (1 - 12 * a * a - 8 * b * b + edge) * 7);
            }
            else if (pet == Species.Fox)
                t = (-y - .26f + .38f * x * x + edge) * 25;
            else if (pet == Species.Aviator && Abs(y - .55f) < .114f && z < .65f)
                color = Leather;
            else if (pet == Species.Mouse)
                t = (-y + .4f * z - .54f + .15f * x + edge) * 16;
            else if (pet == Species.Hedgehog)
                t = (z - .32f + .3f * x - .18f * y + edge) * 20;
            else if (pet == Species.Finch)
                t = (-y - .49f + .19f * z + edge) * 14;
            else if (pet == Species.Penguin)
                t = (z - .51f - .62f * y + .2f * Sin(x * 4) + edge) * 20;
            else if (pet == Species.Dog)
            {
                if (n.X > .14f + .24f * y && z > .2f && y > -.4f && x < .82f)
                    color = Blend(color, dye.Stripe, .66f);
                t = Max(.14f - x - .17f * y, -.25f - y + .12f * z) * 18;
            }
            else if (pet is Species.Bird or Species.Rabbit or Species.Bear)
                t = (-y - .44f + .21f * z + edge) * 24;
            if (pet is Species.Octopus)
            {
                float r = (x - .68f) * (x - .68f) + (y - .42f) * (y - .42f);
                if (r < .011f || (x - .49f) * (x - .49f) + (y - .58f) * (y - .58f) < .004f)
                    color = Blend(color, dye.Cream, .8f);
            }
            if (z > .2f && pet is not (Species.Panda or Species.Penguin))
            {
                float blush = 1 - (x - .59f) * (x - .59f) * 34 - (y + .225f) * (y + .225f) * 90;
                color = Blend(color, 0xfa8975, blush * (pet == Species.BlackCat ? .3f : .65f));
            }
        }
        else if (mark == Mark.Body)
        {
            if (pet == Species.Cat && y > -.12f && Abs(z) < .89f)
            {
                float ring = Abs(z * 3.15f + .14f * x * x - .08f * y);
                float tip = Abs(ring - Round(ring));
                if (tip < .12f + y * .15f + edge && y + .02f > .18f * Sin(8 * z)) color = dye.Stripe;
            }
            t = Wings
                ? (z - .5f - .23f * y) * 18 : (-y - .38f + edge) * 24;
        }
        else if (mark == Mark.Haunch)
            t = (-y - .38f + edge) * 24;
        if (t > 0) color = Blend(color, dye.Cream, t);
        float ink = pet == Species.Bean ? .12f : .037f;
        return Blend(color, noise < 0 ? 0x301919 : 0xfff8de, Abs(noise) * ink);
    }
}
