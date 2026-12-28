using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    void RiversideTail(Skeleton rig, Pose pose, float time, float pace, float phase, float beat)
    {
        bool possum = breed == "possum";
        float rest = Max(rig.Seat, Max(pose.Resting, pose.Action switch
        {
            Act.Sleep => 1,
            Act.Lie => Choreography.Ease(pose.Progress / .11f),
            Act.Wake => Choreography.Ease((1 - pose.Progress) / .6f),
            _ => 0
        }));
        var last = rig.Tail[0];
        var forward = Transform(UnitZ, rig.BodyRotation);
        var frame = Quaternion.CreateFromAxisAngle(UnitY, Atan2(forward.X, forward.Z));
        int count = possum ? 29 : 17;
        float radius = possum ? 5.4f : 12.8f;
        for (int i = 1; i <= count; i++)
        {
            float u = (i - .5f) / count;
            float wave = Sin(2.6f * time - 3.2f * u) + pace * Sin(phase - 4 * u);
            float turn = VisitorTailTurn(pose, u);
            float angle, lift, nextRadius;
            int color;
            if (possum)
            {
                // The first thirteen links carry the curl clear of the hip.
                // Gradually tighten the bend so the tip nests inside the loop.
                float stem = Min(1, (i - .5f) / 13);
                float hook = Max(0, (i - 13.5f) / 16);
                angle = -.76f - .42f * stem - .48f * rest + .26f * pace + .14f * wave + .41f * turn * stem;
                lift = -.68f + 1.17f * stem + .1f * wave + .13f * beat
                    + hook * (4.04f + 1.98f * hook) * (1 - .31f * pace);
                nextRadius = 3.65f - 2.05f * u + 1.62f * Max(0, 1 - 8 * u);
                color = i < 4 ? dye.Stripe : Blend(0xdc7589, 0xffb7b0, u);
            }
            else
            {
                // A heavy rudder sweeps low and wraps round the feet at rest.
                angle = -.51f - 1.42f * u + .5f * pace + .22f * wave + .86f * turn * u;
                angle += rest * (-1.36f - 2.4f * u - angle);
                lift = -.84f + .95f * u + .13f * pace + .08f * wave + .14f * beat * u;
                nextRadius = 12.8f - 10.2f * i / count;
                color = Blend(dye.Fur, dye.Stripe, .09f + .47f * u);
            }
            var next = TailLink(last, frame, angle, lift, possum ? 4 : 4.35f, nextRadius);
            Stroke(last, next, radius - .04f, nextRadius, color);
            if (i % 4 == 0 && next.Y < 17) Shadow(next, nextRadius + 4, .14f);
            last = next;
            radius = nextRadius;
        }
    }

    void PossumFace(Skeleton rig, Pose pose, float time, float beat)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Vector3 skull = new(25, 20.5f, 21);
        Oval(rig.Head, skull, q, dye.Fur, Mark.PlainHead);
        Oval(At(0, -1, 4.5f), new(23.5f, 18.4f, 18.3f), q, dye.Cream);
        int rose = earInk >= 0 ? earInk : 0xf5a5ab;
        float sniff = (pose.Action == Act.Sniff ? 1.8f * Sin(time * 18) : .48f * Sin(time * 5)) + beat;
        var tip = At(0, -9 + sniff, 36);
        Stroke(At(0, -7, 16), At(0, -9 + sniff, 34), 10.4f, 3.7f, dye.Cream);
        for (int s = -1; s <= 1; s += 2)
        {
            var pivot = At(s * 15, 12, -5);
            var ear = q * Quaternion.CreateFromYawPitchRoll(s * .37f, -.08f,
                s * (-.48f + .54f * rig.Ear - .15f * beat));
            Vector3 Rim(float y, float z) => pivot + Transform(new Vector3(0, y, z) * earScale, ear);
            Oval(Rim(7, 0), new Vector3(10.3f, 11.5f, 5.6f) * earScale, ear, dye.Stripe);
            Oval(Rim(7, 3.3f), new Vector3(6.45f, 7.55f, 3.19f) * earScale, ear, rose);
            Oval(Rim(3.1f, 4.8f), new Vector3(4.75f, 3.3f, 2.21f) * earScale, ear, dye.Stripe);
            Stroke(At(-s * 2, 17, 3), At(s * 7, 23, 1), 4.5f, .85f, dye.Fur);
            Eye(rig, pose, skull + 2 * UnitZ, s);
            Oval(At(s * 15.8f, -6, 17), new(3.8f, 1.95f, 1.2f), q * Tilt(s * .19f), Rose);
            for (int j = -1; j <= 1; j += 2)
                Stroke(At(s * 6, -9 + j, 26), At(s * 27, -9 + j * (4 + beat), 23), .58f, .34f, dye.Stripe);
            Stroke(At(0, -12.6f + sniff, 35), At(s * 3.6f, -11.8f, 33), .85f, .65f, Nose);
        }
        if (rig.Mouth > .05f)
            Oval(At(0, -13.5f + sniff, 34), new(3.33f, 3.25f * rig.Mouth, 2.5f), q, 0xb4425a);
        Oval(tip, new(4.5f, 3.45f, 3.76f), q, 0xee8392 | Enamel);
        Oval(tip + Transform(new Vector3(-1.46f, 1.13f, 3.33f), q), new(1.16f, .69f, .66f), q, 0xffe6d9 | Shine);
    }

    void OtterShell(Skeleton rig, float time, float beat)
    {
        // The scallop is pinned at its hinge. Let the fluted edge rock
        // against the bib without taking either hand off its target.
        var hinge = rig.Chest + Transform(new Vector3(0, -15, 17), rig.BodyRotation);
        var q = rig.BodyRotation * Quaternion.CreateFromYawPitchRoll(0, .32f, .07f * Sin(3 * time) + .14f * beat);
        Vector3 At(float x, float y, float z) => hinge + Transform(new Vector3(x, y, z), q);
        Oval(At(0, 6, 0), new(7.7f, 6.5f, 2.8f), q, 0xde6268);
        for (int j = -2; j <= 2; j++)
        {
            float a = .43f * j;
            var end = At(10 * Sin(a), 11.3f * Cos(a), 1.7f);
            Stroke(hinge, end, 1.45f, 2.84f, j % 2 == 0 ? 0xff9687 : 0xffbe96);
            Stroke(At(0, 1, 2), end + Transform(UnitZ * 2.6f, q), .32f, .68f, 0xffd1ac);
        }
        Oval(At(0, .7f, 2.6f), new(2.35f), q, 0xfff4db | Enamel);
    }

    void OtterFace(Skeleton rig, Pose pose, float time, float beat)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Vector3 skull = new(29, 23, 24);
        Oval(rig.Head, skull, q, dye.Fur, Mark.PlainHead);
        Oval(At(0, -10, 6), new(26, 14.1f, 18.2f), q, dye.Cream);
        float twitch = pose.Action == Act.Sniff ? 1.45f * Sin(18 * time) : .32f * Sin(4 * time);
        for (int s = -1; s <= 1; s += 2)
        {
            var ear = q * Quaternion.CreateFromYawPitchRoll(.67f * s, -.18f, -.56f * s);
            var outer = At(s * 23.5f, 13.5f + 5 * rig.Ear + 1.65f * beat, -4);
            Oval(outer, new Vector3(7.25f, 7.8f, 4.9f) * earScale, ear, dye.Fur);
            Oval(outer + Transform(UnitZ * (3 * earScale), ear),
                new Vector3(4.7f, 4.96f, 3.1f) * earScale, ear, earInk >= 0 ? earInk : dye.Stripe);
            Eye(rig, pose, skull, s);
            Oval(At(s * 12.9f, 10.3f, 18.1f), new(4.18f, 1.82f, 1.76f), q * Tilt(-.32f * s), dye.Cream);
            Oval(At(s * 6, -8, 21), new(8.65f, 6.33f, 6.85f), q, dye.Cream);
            Oval(At(s * 18, -6.6f, 18.2f), new(4.3f, 2.3f, 1.51f), q, 0xf78f73);
            for (int j = -1; j <= 1; j++)
            {
                float root = 10 - 2 * Abs(j);
                var dot = At(s * root, -8.49f + j * 2.1f, 26.8f);
                Oval(dot, new(.92f), q, dye.Stripe);
                Stroke(dot, At(s * (33 - 3 * Abs(j)), -8 + (6 + beat) * j + twitch, 21),
                    .58f, .34f, dye.Stripe);
            }
            Stroke(At(0, -10, 27.5f), At(3.4f * s, -11.5f, 26.8f), 1.02f, .87f, Nose);
            Stroke(At(3.4f * s, -11.5f, 26.8f), At(5.92f * s, -10, 27.5f), .88f, .63f, Nose);
        }
        if (rig.Mouth > .05f)
        {
            Oval(At(0, -12, 25.4f), new(4.7f, 5.11f * rig.Mouth, 2.12f), q, 0x692737);
            Oval(At(0, -12 - 2.3f * rig.Mouth, 27), new(3.14f, 2.16f * rig.Mouth, 1), q, Rose);
        }
        Stroke(At(0, -6, 27), At(0, -10, 27.5f), 1.04f, .94f, Nose);
        Oval(At(0, -4.5f + twitch, 27), new(5.66f, 3.83f, 3.49f), q, Nose);
        Oval(At(-1.67f, -3.2f + twitch, 30), new(1.44f, .77f, .68f), q, 0xffecdd | Shine);
    }

    void Bao(Skeleton rig, Pose pose, float time, float beat)
    {
        var q = rig.HeadRotation;
        var s = rig.Squash;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z) * s, q);
        Shadow(rig.Head - UnitY * (25 * s.Y), 44 * s.X, .45f);
        Oval(At(0, -21, 0), new Vector3(34, 11, 29) * s, q, dye.Fur);
        Oval(At(0, -16, 0), new Vector3(35.5f, 7.2f, 30) * s, q, dye.Stripe);
        Oval(At(0, -10, 0), new Vector3(36, 4.75f, 31) * s, q, 0xde5844);
        int green = earInk >= 0 ? earInk : 0x95c84b;
        Oval(At(0, -5, 0), new Vector3(36, 5, 31) * s, q, Blend(green, 0x286d3b, .38f));
        for (int i = 0; i < 18; i++)
        {
            float a = i * MathF.Tau / 18;
            float fold = Sin(7 * a + .32f * Sin(3 * time) + beat);
            var edge = At(32.2f * Sin(a), -5.8f + 1.65f * fold, 27.6f * Cos(a));
            var leaf = q * Quaternion.CreateFromYawPitchRoll(a, -.21f - .2f * fold, .28f * fold);
            Oval(edge, new Vector3(8.67f, 3.6f * earScale, 7.2f * earScale) * s, leaf,
                Blend(green, 0x4a973d, .22f * (1 - fold)));
        }

        var dome = At(0, 9, 0);
        var size = new Vector3(36.5f, 23.4f, 31) * s;
        Oval(dome, size, q, dye.Fur, Mark.PlainHead);
        SoftFace(rig, pose, dome, size);
        // Keep every seed tangent to the reshaped bun through a bounce.
        // The denser back row leaves the eyebrows and eyes clear in front.
        for (int i = 0; i < 25; i++)
        {
            float a = 2.4f * i;
            float height = .98f - .031f * i;
            float r = Sqrt(1 - height * height);
            var n = new Vector3(r * Sin(a), height, r * Cos(a));
            if (n.Z > .35f && height < .57f) continue;
            var normal = Normalize(n / size);
            var seed = dome + Transform(n * size + .35f * normal, q);
            var tangent = q * CuffRotation(normal) * Quaternion.CreateFromAxisAngle(UnitY, a * .74f);
            Oval(seed, new(1.21f, .82f, 2.66f), tangent, 0xfff0c4);
        }
        Neckwear(rig);
        // The pickle stays between the two hand targets, including when
        // the scarf or sweater adds an extra layer around the lower bun.
        var pickle = outfit == Outfit.None ? At(0, -12, 31.5f) : At(0, -17, 35.3f);
        Oval(pickle, new Vector3(6.9f, 6.41f, 2.72f) * s, q, 0x447938);
        Oval(pickle + Transform(UnitZ * (1.5f * s.Z), q), new Vector3(5.66f, 5.18f, 2.15f) * s, q, 0xb5dd60);
        for (int i = 0; i < 3; i++)
        {
            float a = i * MathF.Tau / 3 + .32f;
            var pip = pickle + Transform(new Vector3(2.46f * Sin(a), 2.46f * Cos(a), 3.4f) * s, q);
            Oval(pip, new Vector3(.78f, 1.56f, .52f) * s, q * Tilt(-a), 0xfff4b6);
        }
        for (int i = 0; i < 2; i++) BeanArm(rig, pose, i);
    }
}
