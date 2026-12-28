using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    const int Leather = 0x743927;
    const int Teal = 0x166369;

    const int CanaryGold = 0xf7b21e;
    const int CanaryShade = 0xe69512;

    void BirdBody(Skeleton rig)
    {
        bool canary = pet == Species.Finch;
        bool singer = pet is Species.Bird or Species.Finch;
        var body = (rig.Chest + rig.Hip) * .5f;
        var q = rig.BodyRotation;
        Vector3 At(float x, float y, float z) => body + Transform(new Vector3(x, y, z), q);
        int feather = pet == Species.Penguin && earInk >= 0 ? earInk :
            pet == Species.Aviator ? dye.Fur : dye.Stripe;
        int feet = canary ? CanaryGold : Bill;
        float flight = rig.Flight;
        // Lift clear of the perch before folding the toes back. On descent
        // the feet open again while the wings are still spread.
        float tuck = flight * flight;
        var toes = q * Quaternion.CreateFromAxisAngle(UnitX, 2.8f * tuck);

        Oval(body, canary ? new(20, 21, 20) : new(24, 27, Duck ? 25 : 21), q, dye.Fur, Mark.Body);
        Stroke(rig.Chest, rig.Head, canary ? 13 : 17, canary ? 12 : 16, dye.Fur);
        // Streamlined central feathers lead into shorter outer tail feathers.
        if (pet != Species.Penguin)
        {
            for (int s = -1; s <= 1; s++)
            {
                var start = At(s * 4, 0, -12);
                var end = singer ? At(s * (7 + 4 * flight), 4 + 4 * flight, -41 + Abs(s) * 4) : At(s * 6, 8, -32 + Abs(s) * 4);
                Stroke(start, end, 7, singer ? 2.7f : 2, s == 0 ? feather : Blend(feather, dye.Fur, .32f));
            }
        }

        for (int i = 0; i < 2; i++)
        {
            Wing(rig, i, feather, canary ? 7.6f : pet == Species.Penguin ? 9 * earScale : 9);
            // An opposed rear toe helps a songbird grip the perch.
            var foot = Lerp(rig.Feet[i + 2], rig.Roots[i + 2], .55f * tuck);
            var knee = rig.Knees[i + 2];
            Stroke(rig.Roots[i + 2], knee, singer ? 5 : 7, singer ? 3 : 5, dye.Fur);
            Stroke(knee, foot, singer ? 2.3f : 4.5f, singer ? 2 : 4, feet);
            var ankle = foot + Transform(new Vector3(0, -1, 2), q);
            Oval(ankle, singer ? new(4.3f, 3.5f, 5.4f) : new(8, 5, 11), toes, feet);
            if (singer)
                Stroke(ankle, ankle + Transform(new Vector3(0, -2, -7), toes), 2, 1.4f, feet);
            for (int j = -1; j <= 1; j++)
            {
                var toe = ankle + Transform(new Vector3(j * (singer ? 4 : 6), -2, 10 - 2 * Abs(j)), toes);
                Stroke(ankle, toe, singer ? 2.2f : 4, singer ? 1.5f : 2.6f, feet);
            }
        }
    }

    void Wing(Skeleton rig, int side, int feather, float radius)
    {
        var root = rig.Roots[side];
        var elbow = rig.Knees[side];
        var tip = rig.Feet[side];
        Stroke(root, elbow, radius, radius, feather);
        Stroke(elbow, tip, radius, 4.5f, feather);
        if (Shirt) Sleeve(root, elbow, radius);
        if (mittens) Mitten(elbow, tip, 7.5f);
        if (pet == Species.Penguin) return;

        // Fan the primaries backwards as the wing opens. The leading edge
        // stays attached to the animated wrist for a reach or grab.
        var q = rig.BodyRotation;
        float span = Abs(Dot(tip - root, Transform(UnitX, q)));
        float reach = rig.HandReach(side);
        float open = Math.Clamp((span - 10) / 21, 0, 1);
        // As the elbow leads the recovery stroke, let the trailing edge
        // lag behind it. Use the rig's bend so the feathers follow each beat.
        var bend = elbow - Lerp(root, tip, .5f);
        var sweep = Transform(new Vector3(0, 3.4f - 5 * open + 2 * rig.Flight,
            -4.4f - 1.3f * open - rig.Flight), q) - .34f * rig.Flight * bend;
        sweep = Lerp(sweep, .13f * (elbow - tip) - UnitZ * 2, reach);
        for (int j = 1; j <= 4; j++)
        {
            float t = j * .25f;
            var basePoint = Lerp(elbow, root, t * open);
            var end = Lerp(tip, root, t * open * .69f) + sweep * j;
            Stroke(basePoint, end, radius * .88f, 3.4f - .6f * t, Blend(feather, dye.Fur, .55f * t));
        }
    }

    void Beak(Skeleton rig, float z)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float dz) => rig.Head + Transform(new Vector3(x, y, z + dz), q);
        float open = rig.Mouth;
        if (Duck)
        {
            Oval(At(0, -9.4f - 4 * open, 1), new(10.4f, 2.6f, 9), q, 0xdb6327);
            Oval(At(0, -8.9f - 1.5f * open, 1), new(10.2f, .9f + open, 9.4f), q, 0x822e20);
            Oval(At(0, -6.5f, 1.7f), new(11.3f, 3.3f, 9.3f), q, Bill);
            for (int s = -1; s <= 1; s += 2)
                Oval(At(s * 3.6f, -3.9f, 5), new(1, .7f, 1.4f), q, 0xa44b21);
            return;
        }
        // A tapered singing beak with a separate lower mandible.
        Stroke(At(0, -7.4f, -2), At(0, -7 - 6 * open, 7), 3.7f, 1.1f, pet == Species.Finch ? CanaryShade : 0xd65522);
        Stroke(At(0, -4.7f, -1), At(0, -5.5f, 7.8f), 5, 1.4f, pet == Species.Finch ? CanaryGold : Bill);
    }

    void Goggles(Skeleton rig)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Stroke(At(-6, 15, 24), At(6, 15, 24), 2.6f, 2.6f, Leather | Solid);
        for (int s = -1; s <= 1; s += 2)
        {
            var lens = At(s * 11.8f, 15.7f, 19);
            int leather = (earInk >= 0 ? earInk : Leather) | Solid;
            var plane = q * Quaternion.CreateFromYawPitchRoll(.41f * s, -.57f, 0);
            Vector3 Glass(float x, float y, float z) => lens + Transform(new Vector3(x, y, z), plane);
            Oval(lens, new Vector3(10.8f, 10.6f, 4.3f) * (.55f + .45f * earScale), plane, leather);
            Oval(Glass(0, 0, 1.7f), new(9.7f, 9.7f, 4), plane, 0xf2bd59 | Enamel);
            Oval(Glass(0, 0, 3), new(8.3f, 8.3f, 3.5f), plane, Teal | Enamel);
            Oval(Glass(0, -.5f, 3.5f), new(6.8f, 6.8f, 3.7f), plane, 0x32b8b6 | Enamel);
            Stroke(Glass(-4.5f, 1, 6.6f), Glass(-1.8f, 4.3f, 6.6f), 1.2f, 1.2f, 0xe6fff8 | Shine);
            Oval(Glass(2, 4, 6.6f), new(.95f), plane, 0xe6fff8 | Shine);
            Oval(At(s * 23, 14, 13), new(2.4f), q, 0xf2bd59 | Enamel);
        }
    }
}
