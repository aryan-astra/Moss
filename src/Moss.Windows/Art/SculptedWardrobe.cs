using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    const int Linen = 0xfff2d5 | Solid;
    Outfit outfit;
    bool mittens;
    int wool, rib, trim;
    bool Shirt => outfit is Outfit.Sweater or Outfit.Tee;

    void Dress(Preferences options)
    {
        outfit = options.Outfit;
        mittens = options.Mittens;
        // Share the base, ribbing and embroidery colors with wardrobe.js.
        (wool, rib, trim) = options.Thread switch
        {
            ThreadColor.Berry => (0xde4a68, 0x9d304f, 0xffbc43),
            ThreadColor.Honey => (0xee912a, 0xad541d, 0xb84637),
            ThreadColor.Sky => (0x488eda, 0x315c9d, 0xff9f38),
            ThreadColor.Plum => (0x9861bf, 0x613985, 0xffad58),
            _ => (0x278772, 0x15564e, 0xffab36)
        };
        // A custom coat can use exactly the same RGB as any thread.
        wool |= Solid;
        rib |= Solid;
        trim |= Solid;
    }

    // The garment follows the same moving axes as the coat. Repeat a
    // diamond around the barrel and narrow the stitches toward the hem.
    int Fabric(Vector3 n, bool wrap)
    {
        bool upright = wrap || Wings;
        float v = upright ? n.Y : n.Z;
        float u = Atan2(n.X, upright ? n.Z : -n.Y) / MathF.Tau;
        if (outfit == Outfit.Tee)
        {
            // Sew the heart across the first stripe. Two rounded lobes
            // meet at the notch above the point.
            float x = Abs((u - .063f) * 25), y = (v + .12f) * 5.5f;
            if (x < 1 && y > 1.25f * x - 1 &&
                (y <= .25f || (x - .5f) * (x - .5f) + (y - .25f) * (y - .25f) < .25f))
                return trim;
            if (Abs(v + .43f) < .09f || Abs(v + .15f) < .09f) return Linen;
            return v > .67f ? rib : wool;
        }
        float angle = u * 14;
        if (Abs(v) > .61f)
            return Blend(rib, wool, .3f + .25f * Cos(3 * MathF.Tau * angle));
        if (Abs(Abs(v) - .42f) < .045f) return Linen;
        float column = Round(angle);
        float diamond = Abs(angle - column) * 2.4f + Abs(v) * 3.5f;
        if (diamond < 1) return diamond < .5f && ((int)column & 1) == 0 ? trim : Linen;
        return Blend(wool, rib, .06f + .055f * Cos(4 * MathF.Tau * angle));
    }

    void Neckwear(Skeleton rig)
    {
        if (outfit == Outfit.None) return;
        bool bean = pet == Species.Bean, soft = bean || pet == Species.Octopus;
        var q = soft ? rig.HeadRotation : rig.BodyRotation;
        var s = rig.Squash;
        float breadth = pet switch
        {
            Species.Bean => 39, Species.Octopus => 30,
            Species.Bear or Species.Panda => 26,
            Species.Mouse => 17, Species.Hedgehog => 23, Species.Finch => 20,
            Species.BlackCat => 19, _ => Wings ? 24 : 22
        };
        float front = bean ? 34 : Wings ? 24 : breadth + 2;
        var origin = soft ? rig.Head : rig.Chest;
        Vector3 At(float x, float y, float z) => origin + Transform(new Vector3(x, y, z) * s, q);
        if (Shirt && soft)
        {
            Oval(At(0, -20, 0), new Vector3(breadth, 11, front) * s, q, wool, Mark.Wrap);
            return;
        }
        float height = soft ? -17 : Wings ? -2 : -4;
        if (Shirt)
        {
            Oval(At(0, height, 0), new(breadth, 3, front), q, outfit == Outfit.Tee ? Linen : rib);
            return;
        }
        var loop = At(0, height, 0);
        Oval(loop, new Vector3(breadth + 2, 6, front + 2) * s, q, wool);
        Oval(At(0, height - 2, 0), new Vector3(breadth + 2.5f, 1.2f, front + 2.5f) * s, q, Linen);
        var knot = At(breadth * .62f, height - 2, front * .81f);
        var end = At(breadth + 4, height - (soft ? 9 : 16), front * .6f);
        Stroke(knot, end, 5, 4, wool);
        Stroke(Lerp(knot, end, .69f), Lerp(knot, end, .78f), 4.9f, 4.8f, Linen);
        Oval(knot, new(6, 6, 5), q, rib);
        var outward = Transform(UnitZ, q);
        Oval(knot + outward * 2, new(5, 5, 4), q, wool);
        Oval(knot + outward * 5.5f, new(2.55f, 2.35f, 1.5f), q, trim | Enamel);
        for (int j = -1; j <= 1; j++)
            Stroke(end, end + Transform(new Vector3(4 + j * 2, -4 + j * 2, 1), q), 1.65f, 1.35f, rib);
    }

    // A folded cuff is a thin disk across the limb. Either direction of
    // its axis gives the same oval, so use the nearer pole for the rotation.
    static Quaternion CuffRotation(Vector3 axis)
    {
        if (axis.Y < 0) axis = -axis;
        return Quaternion.Normalize(new Quaternion(Cross(UnitY, axis), 1 + axis.Y));
    }

    void Sleeve(Vector3 root, Vector3 elbow, float radius)
    {
        float length = outfit == Outfit.Sweater ? .93f : .52f;
        var cuff = Lerp(root, elbow, length);
        Stroke(root, cuff, radius + 2.2f, radius + .7f, wool);
        var axis = elbow - root;
        if (axis.LengthSquared() < .01f) return;
        axis = Normalize(axis);
        Oval(cuff + axis * (.17f * radius), new(radius + 1.8f, 3.4f, radius + 1.8f), CuffRotation(axis),
            outfit == Outfit.Tee ? Linen : rib);
    }

    void Mitten(Vector3 wrist, Vector3 tip, float radius)
    {
        var arm = tip - wrist;
        float length = arm.Length();
        var axis = length < .1f ? UnitZ : arm / length;
        var q = CuffRotation(axis);
        // A rounded paw has no world-space thumb to jump sides when the
        // wrist turns upright. Keep even a folded cuff on its own forearm.
        var cuff = tip - axis * Min(.77f * radius, .8f * length);
        Oval(tip - axis * (.12f * radius), new(radius, .91f * radius, radius), q, wool);
        Oval(cuff, new(radius, .41f * radius, radius), q, Linen);
    }
}
