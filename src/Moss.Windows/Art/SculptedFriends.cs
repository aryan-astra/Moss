using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    Palette FriendPalette() => breed switch
    {
        "capybara" => new(0xcf9058, 0x81462f, 0xedb980, 0x52ceb6),
        "hamster" => new(0xf7ad69, 0xa95336, 0xfff1d5, 0xb383f1),
        _ => new(0xfffefd, 0xdce9fb, 0xfff8df, 0x3ecbff)
    };

    void Friend(Skeleton rig, Pose pose)
    {
        bool small = breed == "hamster";
        float span = small ? 28 : 35;
        Shadow(rig.Hip, span, .24f);
        Shadow(rig.Chest, span, .2f);
        Shadow(rig.Head, span * .8f, .13f);
        for (int i = Wings ? 2 : 0; i < 4; i++)
        {
            var foot = rig.Feet[i];
            Shadow(foot, 14, .08f + .14f * Math.Clamp((24 - foot.Y) / 17, 0, 1));
            if (foot.Y < 11) Shadow(foot, 8, .22f * Math.Clamp((11 - foot.Y) * .2f, 0, 1));
        }
        float time = pose.ReducedMotion ? 0 : pose.Time;
        float beat = pose.Listening && !pose.ReducedMotion ? pose.Beat * (1 - rig.Doze) : 0;
        if (Wings) Ducky(rig, pose, time, beat);
        else
        {
            RodentBody(rig, pose, small, time);
            RodentHead(rig, pose, small, time, beat);
        }
        Neckwear(rig);
    }

    void RodentBody(Skeleton rig, Pose pose, bool small, float time)
    {
        var q = rig.BodyRotation;
        var body = (rig.Hip + rig.Chest) * .5f;
        var axis = Normalize(rig.Chest - rig.Hip);
        var lateral = Transform(UnitX, q);
        var side = Normalize(lateral - axis * Dot(lateral, axis));
        var up = Cross(axis, side);
        float breadth = small ? 19 : 26, height = small ? 18 : 22;
        if (float.IsFinite(up.X))
        {
            var spine = Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                side.X, side.Y, side.Z, 0, up.X, up.Y, up.Z, 0,
                axis.X, axis.Y, axis.Z, 0, 0, 0, 0, 1));
            float length = Distance(rig.Hip, rig.Chest) * .5f + height;
            Oval(body, new(breadth, height, length), spine, dye.Fur, Mark.PlainBody);
            if (!Shirt)
                Oval(body + axis * 5 - up * (height * .42f),
                    new(breadth * .86f, height * .64f, length * .83f), spine, dye.Cream, Mark.Fur);
        }
        Oval(rig.Hip, new(breadth, height, height), q, dye.Fur, Mark.Fur);
        Stroke(rig.Chest, rig.Head, breadth * .78f, breadth * .67f, dye.Fur);
        if (small)
        {
            var puff = rig.Hip + Transform(new Vector3(0, 3 + 1.2f * Sin(4 * time), -17), q);
            Oval(puff, new(6, 5.5f, 5.8f), q, dye.Cream, Mark.Fur);
        }
        for (int i = 0; i < 4; i++)
        {
            if (small) Paw(rig, pose, i);
            else CapyFoot(rig, pose, i);
        }
    }

    void CapyFoot(Skeleton rig, Pose pose, int i)
    {
        bool fore = i < 2;
        var q = rig.BodyRotation;
        var root = rig.Roots[i];
        var knee = rig.Knees[i];
        var foot = rig.Feet[i];
        Stroke(root, knee, fore ? 10 : 13, 8, dye.Fur);
        if (fore && Shirt) Sleeve(root, knee, 8);
        if (!fore) Oval(Lerp(root, knee, .35f), new(14, 15, 14), q, dye.Fur, Mark.Fur);
        Stroke(knee, foot, 8, 6.2f, Blend(dye.Fur, dye.Stripe, .22f));
        if (fore && mittens)
        {
            Mitten(knee, foot, 10);
            return;
        }
        float reach = rig.HandReach(i);
        if (pose.Travel == TravelMode.Climb) q *= Quaternion.CreateFromAxisAngle(UnitX, -1.41f * pose.Lift);
        else if (fore)
            q *= Quaternion.CreateFromAxisAngle(UnitX, -1.65f * Math.Clamp((foot.Y - 10) / 29, 0, 1));
        var center = foot + Transform(UnitZ, q) * (2 - 2 * reach);
        Oval(center, new(8.4f, 6, 9), q, dye.Stripe, Mark.Fur);
        // Four webbed fingers on each forefoot, three on each hind foot.
        int count = fore ? 4 : 3;
        for (int j = 0; j < count; j++)
        {
            float finger = j - (count - 1) * .5f;
            var toe = center + Transform(new Vector3(finger * (fore ? 4 : 5), -1, 7 - Abs(finger) - 2 * reach), q);
            Oval(toe, new(2.7f, 3.4f, 4), q, Blend(dye.Stripe, 0x341e28, .32f));
        }
    }

    void RodentHead(Skeleton rig, Pose pose, bool small, float time, float beat)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Vector3 radius = small ? new(25, 21, 21) : new(29, 24, 25);
        Oval(rig.Head, radius, q, dye.Fur, Mark.PlainHead);
        float nibble = pose.Action is Act.Idle or Act.Sit
            ? Pow(Max(0, Sin(1.91f * time - 1.04f)), 6) * (.5f + .5f * Sin(22 * time)) : 0;
        float munch = Max(nibble * (1 - rig.Doze), rig.Mouth);
        if (small)
        {
            Oval(At(0, -9, 12), new(19, 11.7f, 10), q, dye.Cream, Mark.Fur);
            Oval(At(0, -1, 17), new(5.2f, 11, 5.1f), q, dye.Cream, Mark.Fur);
        }
        else Oval(At(0, -7, 2), new(29.3f, 17.4f, 21.8f), q, dye.Fur, Mark.Fur);
        for (int s = -1; s <= 1; s += 2)
        {
            float flick = rig.Ear + (small ? .24f : .06f) * beat;
            var ear = q * Quaternion.CreateFromYawPitchRoll(.39f * s, -.23f, s * (flick - .4f));
            var basePoint = small ? At(17 * s, 16 + 2 * beat, -3) : At(21 * s, 17, -3);
            float size = (small ? 8.5f : 6.9f) * earScale;
            int shell = earInk >= 0 ? earInk : Blend(dye.Stripe, dye.Fur, .3f);
            Oval(basePoint, new Vector3(1, 1.14f, .58f) * size, ear, shell, Mark.Fur);
            Oval(basePoint + Transform(UnitZ, ear) * (.29f * size), new Vector3(.68f, .81f, .43f) * size,
                ear, small ? 0xffa5a1 : Blend(shell, 0x361824, .56f));
            var cheek = q * Quaternion.CreateFromYawPitchRoll(.65f * s, .22f, .07f * s);
            if (small)
            {
                float fullness = 2.3f * munch + 1.4f * rig.Blush + beat;
                Oval(At(s * (16 + .45f * fullness), -8, 8), new(11.6f + fullness, 10.2f, 11.4f), q, dye.Cream, Mark.Fur);
                Oval(At(s * (20 + .63f * fullness), -7, 18.6f), new(4.7f, 2.1f, 1.6f), cheek, Rose);
            }
            else
            {
                Oval(At(s * 20, -6.2f, 17.1f), new(4.7f, 2.2f, 1.8f), cheek, 0xed846c);
                var brow = q * Quaternion.CreateFromYawPitchRoll(.4f * s, -.44f, -.1f * s);
                Oval(At(12 * s, 11 + .8f * rig.Lid, 19.7f), new(4.6f, 1.5f, 1.45f), brow, dye.Cream);
            }
            Eye(rig, pose, radius, s);
        }
        if (small) HamsterMuzzle(rig, munch);
        else CapyMuzzle(rig, time, beat);
    }

    void HamsterMuzzle(Skeleton rig, float munch)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        if (munch > .08f) Oval(At(0, -10, 22), new(2.4f, 3.6f * munch, 1.35f), q, 0x942945);
        for (int s = -1; s <= 1; s += 2)
        {
            Oval(At(4 * s, -7, 19), new(6.6f, 5, 4), q, dye.Cream, Mark.Fur);
            Stroke(At(0, -7, 22.7f), At(s * 2, -9 - munch, 22.9f), .84f, .81f, Nose);
            Stroke(At(s * 2, -9 - munch, 22.9f), At(s * 4, -8, 22.8f), .81f, .64f, Nose);
            if (Dot(Transform(UnitZ, q), Toward) < -.3f) continue;
            for (int j = 0; j < 2; j++)
                Stroke(At(s * 9, -8 - 2 * j, 21), At(s * 30, -6 - 8 * j + munch, 19), .67f, .27f, 0x874540);
        }
        Oval(At(0, -5.5f, 23), new(3.4f, 1.9f, 2.2f), q, 0xf47a88 | Enamel);
        Stroke(At(0, -5.5f, 23), At(0, -7.2f, 23.4f), 1.95f, .8f, 0xf47a88 | Enamel);
        if (anime)
        {
            var knot = At(-10, 15, 12.7f);
            var bow = q * Quaternion.CreateFromYawPitchRoll(-.4f, -.7f, -.28f);
            for (int s = -1; s <= 1; s += 2)
                Oval(knot + Transform(UnitX, bow) * (s * 4.2f), new(4.3f, 4.8f, 2.7f), bow, 0xf25982);
            Oval(knot + Transform(UnitZ, bow) * 2, new(2.9f), bow, 0xffd767 | Enamel);
        }
    }

    void CapyMuzzle(Skeleton rig, float time, float beat)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        int brown = Blend(dye.Stripe, dye.Fur, .26f);
        Stroke(At(-6, -10, 24), At(6, -10, 24), 9, 9, brown);
        Oval(At(0, -12, 23), new(15, 9.4f, 9), q, dye.Stripe, Mark.Fur);
        float smile = Max(rig.Blush, Max(rig.HandReach(0), rig.HandReach(1)));
        Stroke(At(0, -9, 33), At(0, -14, 32.2f), .81f, .87f, Nose);
        for (int s = -1; s <= 1; s += 2)
        {
            Oval(At(s * 6.1f, -7, 32.4f), new(2.25f, 1.75f, 1.1f), q * Tilt(s * .27f), 0x361c27);
            Oval(At(s * 10, -11, 32), new(.91f), q, dye.Cream);
            Oval(At(s * 7.8f, -12.8f, 32.5f), new(.74f), q, dye.Cream);
            Stroke(At(0, -14.5f - rig.Mouth, 32), At(s * 5, -13 + 1.5f * smile, 32.5f), 1, .69f, Nose);
        }

        // The lily rocks on the crown independently of the ears.
        var basePoint = At(0, 23.6f + beat, 2);
        var pad = q * Tilt(.10f * Sin(3.14f * time) + .22f * beat);
        Oval(basePoint, new(14, 2.9f, 10.8f), pad, 0x67b984);
        for (int i = 0; i < 5; i++)
        {
            var petal = pad * Quaternion.CreateFromAxisAngle(UnitY, i * MathF.Tau / 5) * Tilt(.83f);
            Oval(basePoint + Transform(UnitY, petal) * 5.2f + Transform(UnitY, pad) * 1.7f,
                new(3.5f, 6, 3.7f), petal, 0xec85a1);
        }
        Oval(basePoint + Transform(UnitY, pad) * 6.9f, new(4, 5.4f, 4), pad, 0xffb7ca);
        Oval(basePoint + Transform(new Vector3(0, 3.8f, 7), pad), new(3.6f, 2.2f, 2), pad, 0xffd766);
    }

    void Ducky(Skeleton rig, Pose pose, float time, float beat)
    {
        var q = rig.BodyRotation;
        var body = (rig.Chest + rig.Hip) * .5f;
        Vector3 At(float x, float y, float z) => body + Transform(new Vector3(x, y, z), q);
        float flight = rig.Flight;
        float phase = pose.ReducedMotion ? 0 : pose.Phase;
        float heave = flight * Sin(phase);
        float fan = flight * (.76f - .24f * Cos(phase));
        float sway = 1.5f * Sin(3.6f * time) + 2 * beat;
        Oval(body, new(24, 26, 26 + 3 * flight), q, dye.Fur, Mark.PlainBody);
        Stroke(rig.Chest, rig.Head, 17, 16, dye.Fur);
        for (int j = -1; j <= 1; j++)
        {
            var end = At(j * (7 + 6 * fan) + sway, 13 - 6 * flight + 3 * heave, -36 + Abs(j) * 4 - 5 * flight);
            Stroke(At(j * 4, 0, -16), end, 8, 2.8f, Blend(dye.Fur, dye.Stripe, .25f * Abs(j)));
        }
        for (int i = 0; i < 2; i++)
        {
            DuckyWing(rig, pose, i, heave, fan);
            var foot = rig.Feet[i + 2];
            var knee = rig.Knees[i + 2];
            Stroke(rig.Roots[i + 2], knee, 7.5f, 5.5f, dye.Fur);
            Stroke(knee, foot, 4.5f, 4, Bill);
            var toes = q * Quaternion.CreateFromAxisAngle(UnitX, 1.95f * flight - .18f * heave);
            var web = foot + Transform(UnitZ * 3, toes);
            Oval(web, new(8.8f, 5.1f, 11), toes, Bill);
            for (int j = -1; j <= 1; j++)
            {
                var toe = web + Transform(new Vector3(j * 6, -1.6f, 10 - 2 * Abs(j)), toes);
                Stroke(web, toe, 4.9f, 3, Bill);
            }
        }

        if (outfit == Outfit.None)
        {
            const int blue = 0x3274f5;
            Oval(At(0, 5, 0), new(25.8f, 6.7f, 28), q, blue);
            for (int s = -1; s <= 1; s += 2)
            {
                Stroke(At(14 * s, 5, 20), At(0, -5, 25), 5.3f, 4.2f, blue);
                var knot = At(0, 6, -26);
                var bend = At(s * 5 + sway, 1 + 8 * flight, -32 - 3 * flight);
                var end = At(s * 8 + 2 * sway, -6 + flight * 17 + heave * 3, -35 - 11 * flight);
                Stroke(knot, bend, 3.7f, 4.5f, blue);
                Stroke(bend, end, 4.5f, 2.4f, blue);
            }
            Oval(At(0, -3, 28), new(4, 4, 2.2f), q, 0xffc735 | Enamel);
            Oval(At(-1, -2, 30), new(.97f), q, 0xfff4a2 | Shine);
        }
        DuckyHead(rig, pose, time, beat, heave);
    }

    void DuckyWing(Skeleton rig, Pose pose, int i, float heave, float fan)
    {
        var root = rig.Roots[i];
        var elbow = rig.Knees[i];
        var wrist = rig.Feet[i];
        float reach = rig.HandReach(i);
        bool tap = pose.Action == (i == 0 ? Act.Left : Act.Right);
        if (tap && !mittens && reach > .02f)
            wrist = DuckySword(root, wrist, reach);
        int feather = Blend(dye.Fur, dye.Stripe, .23f);
        Stroke(root, elbow, 9.6f, 9, feather);
        Stroke(elbow, wrist, 9, 5.2f, feather);
        if (Shirt) Sleeve(root, elbow, 9);
        if (mittens) Mitten(elbow, wrist, 7.5f);

        // The leading edge follows the wrist. The tips trail the power
        // stroke, then close towards the elbow as the wing folds.
        var q = rig.BodyRotation;
        float span = Abs(Dot(wrist - root, Transform(UnitX, q)));
        float open = Math.Clamp((span - 10) / 21, 0, 1);
        var sweep = Transform(new Vector3(0, 3 - 4 * open - 2.4f * heave, -4.4f - 2.4f * fan), q);
        sweep = Lerp(sweep, .13f * (elbow - wrist) - Transform(UnitZ, q) * 1.7f, reach);
        for (int j = 1; j <= 4; j++)
        {
            float u = .25f * j;
            var end = Lerp(wrist, root, u * open * .72f) + sweep * j;
            Stroke(Lerp(elbow, root, u * open), end, 7.8f, 4.2f - .94f * u,
                Blend(dye.Fur, dye.Stripe, .16f + .4f * u));
        }
    }

    Vector3 DuckySword(Vector3 shoulder, Vector3 tip, float draw)
    {
        // Work back from the actual click so the tip always lands on target.
        var delta = tip - shoulder;
        float length = delta.Length();
        if (length < 1) return tip;
        var axis = delta / length;
        var side = Cross(axis, Toward);
        if (side.LengthSquared() < .01f) side = Cross(axis, UnitY);
        side = Normalize(side);
        var hand = tip - axis * (Min(30, length * .71f) * draw);
        var guard = hand + axis * (6 * draw);
        Stroke(hand - axis * (6 * draw), guard, 2.7f * draw, 2.7f * draw, 0x91543a);
        Stroke(guard, tip, 4 * draw, 1.25f * draw, 0x9dbfea | Enamel);
        Stroke(guard + side * (2 * draw), tip, 1.61f * draw, .68f * draw, 0xf1fdff | Shine);
        Stroke(guard - side * (9 * draw), guard + side * (9 * draw), 2.4f * draw, 2.4f * draw, 0xffc63b | Enamel);
        Oval(guard + Toward * (2.5f * draw), new(3 * draw), Quaternion.Identity, 0x569fff | Enamel);
        return hand;
    }

    void DuckyHead(Skeleton rig, Pose pose, float time, float beat, float heave)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Vector3 radius = new(30, 27, 26);
        Oval(rig.Head, radius, q, dye.Fur, Mark.PlainHead);
        float sway = 1.7f * Sin(2.8f * time) + 3 * beat + 4 * rig.Ear;
        for (int j = -1; j <= 1; j++)
        {
            float height = 14 - 3 * Abs(j) + 1.5f * heave;
            var tip = At(8 * j + sway, 22 + height * earScale, -6 - 5 * rig.Flight);
            Stroke(At(4 * j, 21, 0), tip, 6 * earScale, 3.1f * earScale, earInk >= 0 ? earInk : dye.Fur);
        }
        Beak(rig, radius.Z);

        // Slide the shades onto the brow as the head dips so the closed
        // eyelids stay visible. The illustrated style wears them there all day.
        float glance = pose.Action == Act.Idle ? Pow(Max(0, Sin(.87f * time - 1)), 18) : 0;
        float peek = Max(glance, Max(rig.HandReach(0), rig.HandReach(1)));
        float high = anime ? 1 : rig.Doze;
        float y = -1 + 17 * high - (1 - high) * (9 * peek + rig.Lid);
        float z = 25 * Sqrt(1 - y * y / (radius.Y * radius.Y));
        const int ink = 0x18172a;
        int lens = anime ? 0x493990 : Blend(ink, dye.Iris, .12f);
        float size = anime ? 1 : eyeScale;
        Stroke(At(-5, y + 2, z + 2), At(5, y + 2, z + 2), 1.65f, 1.65f, ink);
        for (int s = -1; s <= 1; s += 2)
        {
            if (high > 0 || peek > .25f) Eye(rig, pose, radius, s);
            if (high < .55f && peek <= .25f) Oval(At(s * 12, 10, 21.7f), new(4.7f, 1.24f, 1.5f),
                q * Quaternion.CreateFromYawPitchRoll(.4f * s, -.39f, .18f * s), ink);
            Oval(At(s * 18, -8, 19.3f), new(4.5f, 1.9f, 1.8f),
                q * Quaternion.CreateFromYawPitchRoll(.65f * s, .3f, 0), Rose);
            var frame = q * Quaternion.CreateFromYawPitchRoll(.41f * s, -y / 26, .21f * s);
            var center = At(s * 11.5f, y, z);
            Vector3 Glass(float x, float v, float w) => center + Transform(new Vector3(x, v * size, w), frame);
            float width = 11 * (1 + .45f * (size - 1));
            Oval(center, new(width, 7.7f * size, 3.3f), frame, ink);
            Oval(Glass(0, -.3f, 1.2f), new(width - 1, 6.5f * size, 2.6f), frame, lens | Enamel);
            Stroke(Glass(-s * (width - 3), 3, 1), Glass(s * width, 4, 0), 1.6f, 1.7f, ink);
            Stroke(Glass(s * width, 4, 0), At(29 * s, 4, 0), 1.75f, 1.3f, ink);
            Stroke(Glass(-5, -.4f, 3.5f), Glass(-1, 3.5f, 3.4f), 1.1f, 1.1f, 0xeafaff | Shine);
            Stroke(Glass(-.8f, -.7f, 3.9f), Glass(1, 1.2f, 3.9f), .68f, .68f, 0xa4d7ff | Shine);
        }
    }
}
