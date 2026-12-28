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
    Vector3 sleeveAcross;
    float drapeSin, drapeCos;
    bool Shirt => outfit is Outfit.Sweater or Outfit.Tee;

    void Dress(Preferences options, Skeleton rig)
    {
        outfit = options.Outfit;
        mittens = options.Mittens;
        sleeveAcross = Transform(Wings ? UnitY : UnitX, rig.BodyRotation);
        // The front of a shirt folds toward the chest in a sit. Rotate
        // its weave once per pose so the pattern stays below the collar.
        (drapeSin, drapeCos) = Shirt && rig.Seat > 0 ? SinCos(.92f * rig.Seat) : (0f, 1f);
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

    // Use the actual torso axes, including when the spine is nearly upright.
    // The rows dip at the chest and lift slightly across the shoulders.
    int Fabric(Vector3 n, bool wrap)
    {
        bool upright = wrap || Wings;
        float front = upright ? n.Z : -n.Y;
        float along = upright ? n.Y : n.Z;
        if (!upright && drapeSin != 0)
            (front, along) = (front * drapeCos + along * drapeSin, along * drapeCos - front * drapeSin);
        float v = along + .046f * front;
        float u = Atan2(n.X, front) / MathF.Tau;
        if (outfit == Outfit.Tee) return Jersey(u, v);

        // Fourteen diamonds around the barrel. Two loops per repeat join
        // the pattern to the ribbing. Use the distance to the nearest loop
        // rather than a screen-space grain which would crawl during turns.
        float repeat = u * 14, row = Abs(v);
        float stitch = Abs(2 * repeat - Round(2 * repeat));
        if (row > .57f)
        {
            int yarn = Ribbing(2 * repeat, row);
            return Blend(yarn, rib, 1 - Abs(row - .59f) * 32);
        }
        if (row > .34f)
        {
            float loop = Abs(row - .49f - (v > 0 ? .14f : -.14f) * (stitch - .25f));
            int yarn = Blend(wool, Linen, Max(0, .34f - loop * 8));
            return Blend(yarn, Linen, (.049f - Abs(row - .39f)) * 26);
        }
        float column = Round(repeat);
        float diamond = Abs(repeat - column) * 2.42f + row * 3.57f;
        float thread = v * 9 - stitch * .74f;
        int cloth = Blend(wool, rib, .34f * Abs(thread - Round(thread)));
        // Soften the edges by about one sample at desktop size.
        float sharpness = Min(11, 3.6f * scale);
        int detail = Blend(cloth, Linen, .5f + (1 - diamond) * sharpness);
        return ((int)column & 1) == 0 ? Blend(detail, trim, .5f + (.51f - diamond) * sharpness) : detail;
    }

    int Ribbing(float repeat, float row)
    {
        float ridge = 2 * Abs(repeat - Round(repeat));
        // Fade the ridges where they converge at a pole.
        float relief = Math.Clamp((.96f - row) * 5, 0, 1);
        int yarn = Blend(rib, wool, .54f + (.46f - ridge * ridge) * relief);
        return Blend(yarn, Linen, .12f * relief * (1 - ridge));
    }

    // A folded edge casts a shallow shadow against the sleeve. Keep the
    // cream cotton trim smoother than the ribbed collar and knitted cuffs.
    int Binding(Vector3 n, int color)
    {
        float fold = Abs(n.Y);
        if (color == Linen)
            return Blend(Linen, rib, Max(0, .33f - Abs(fold - .42f) * 1.9f));
        float loops = color == rib ? 28 : 14;
        int yarn = Ribbing(loops * Atan2(n.X, n.Z) / MathF.Tau, fold);
        return Blend(yarn, rib, Max(0, fold - .42f));
    }

    int Jersey(float u, float v)
    {
        // A crew neck, diagonal raglan seams and a turned-up hem. The
        // seams meet in pairs at the underarms on both sides of the body.
        if (v > .64f) return Blend(rib, Linen, (v - .64f) * 20);
        if (v < -.59f) return Blend(rib, wool, .81f - Max(0, .75f - Abs(v + .63f) * 23));
        float stripe = Min(Abs(v + .43f), Abs(v + .13f));
        int cloth = Blend(wool, Linen, .5f + (.085f - stripe) * Min(55, 20 * scale));
        float side = Abs(Abs(u) - .25f);
        if (v > -.05f)
        {
            float seam = side - .036f - .22f * v;
            cloth = Blend(cloth, rib, .68f - 40 * Abs(seam + .006f));
            cloth = Blend(cloth, Linen, .38f - 29 * Abs(seam - .008f));
        }
        // A shallow tuck narrows toward the centre, under the lower stripe.
        if (v < -.24f && side < .16f)
        {
            float fold = v + .54f - side;
            cloth = Blend(cloth, rib, (.35f - 8 * Abs(fold)) * (1 - 6.25f * side));
        }
        // The heart is sewn to the stripe, a little to one side of centre.
        float x = Abs((u - .063f) * 25), y = (v + .12f) * 5.5f;
        if (x > 1.2f || y is < -1.2f or > .95f) return cloth;
        float edge = y > .25f ? .25f - (x - .5f) * (x - .5f) - (y - .25f) * (y - .25f)
            : Min(1 - x, y + 1 - 1.25f * x);
        return Blend(Blend(cloth, rib, .94f + edge * 5), trim, .5f + edge * 6);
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
            float roll = outfit == Outfit.Tee ? 2.6f : 3.65f;
            Oval(At(0, height, 0), new Vector3(breadth, roll, front) * s, q,
                outfit == Outfit.Tee ? Linen : rib, Mark.Binding);
            return;
        }
        var loop = At(0, height, 0);
        Oval(loop, new Vector3(breadth + 2, 6, front + 2) * s, q, rib, Mark.Binding);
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

    // A plain disk has no preferred twist. For textured cuffs project the
    // shoulder line onto the cuff so the ribs turn with the arm instead of
    // changing sides when a raised paw passes through the horizontal.
    Quaternion SleeveRotation(Vector3 axis)
    {
        var across = sleeveAcross - axis * Dot(sleeveAcross, axis);
        if (across.LengthSquared() < .0001f) return CuffRotation(axis);
        across = Normalize(across);
        var front = Cross(across, axis);
        return Quaternion.CreateFromRotationMatrix(new Matrix4x4(
            across.X, across.Y, across.Z, 0, axis.X, axis.Y, axis.Z, 0,
            front.X, front.Y, front.Z, 0, 0, 0, 0, 1));
    }

    void Sleeve(Vector3 root, Vector3 elbow, float radius)
    {
        bool knit = outfit == Outfit.Sweater;
        var cuff = Lerp(root, elbow, knit ? .93f : .52f);
        Stroke(root, cuff, radius + 2.2f, radius + (knit ? 1.05f : .7f), wool);
        var axis = elbow - root;
        if (axis.LengthSquared() < .01f) return;
        axis = Normalize(axis);
        var rotation = SleeveRotation(axis);
        float breadth = radius + 1.85f, roll = knit ? 3.95f : 2.65f;
        Oval(cuff + axis * (.17f * radius), new(breadth, roll, breadth), rotation,
            knit ? wool : Linen, Mark.Binding);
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
        Oval(cuff, new(radius, .41f * radius, radius), q, Linen, Mark.Binding);
    }
}
