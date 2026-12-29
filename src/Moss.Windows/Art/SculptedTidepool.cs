using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    Palette TidepoolPalette() => breed switch
    {
        "hermit" => new(0xf66b49, 0xb93336, 0xffac67, 0x3eb9e0),
        "frog" => new(0x72c779, 0x37947c, 0xfff1b5, 0xf0bb30),
        _ => new(0xffbac6, 0xe57a9d, 0xfff0df, 0x679ada)
    };

    void Tidepool(Skeleton rig, Pose pose)
    {
        bool crab = breed == "hermit", frog = breed == "frog";
        float time = pose.ReducedMotion ? 0 : pose.Time;
        float phase = pose.ReducedMotion ? 0 : pose.Phase;
        float travel = pose.ReducedMotion ? 0 : Math.Clamp(pose.Speed / 170, 0, 1);
        float beat = pose.Listening && !pose.ReducedMotion ? pose.Beat * (1 - rig.Doze) : 0;
        // A perched crab keeps its shell and eyestalks clear of the claws.
        float rest = pose.Action == Act.Lie ? Math.Clamp(pose.Progress * 8, 0, 1) : (crab ? .45f : 1) * rig.Doze;
        var body = rig.BodyRotation;
        var head = rig.HeadRotation;
        Vector3 Local(float x, float y, float z) => Transform(new Vector3(x, y, z), body);
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), head);
        // Keep the amphibian's spine low between the two girdles. The
        // axolotl flexes across the diagonal planted feet on each stroke.
        var pelvis = frog ? rig.Hip : rig.Hip + Local(crab ? 0 : -4 * travel * Sin(phase), -7, -11);
        var chest = frog ? rig.Chest : rig.Chest + Local(0, -6, 4);
        var center = Lerp(pelvis, chest, .52f);
        Shadow(pelvis, 32, .25f);
        Shadow(chest, 29, .21f);
        Shadow(rig.Head, 25, .13f);
        if (crab) HermitShell(rig, pose, center, phase, travel, rest);
        else if (!frog) AxolotlFin(rig, pose, pelvis, time, phase, travel, rest);

        var spine = Transform(chest - pelvis, Quaternion.Conjugate(body));
        var pitch = -Atan2(spine.Y, Max(3, spine.Z));
        var axis = body * Quaternion.CreateFromAxisAngle(UnitX, pitch);
        float breadth = frog ? 24 : crab ? 23 : 20;
        float length = Max(23, spine.Length() * .5f + 13);
        Stroke(chest, rig.Head, breadth * .68f, breadth * .73f, dye.Fur);
        Oval(center, new(breadth, frog ? 21 : 16, length), axis, dye.Fur, Mark.PlainBody);
        if (!Shirt)
            Oval(center + Transform(new Vector3(0, -4, 4), axis),
                new(breadth - 4, frog ? 18 : 13, length - 3), axis, dye.Cream);
        if (outfit != Outfit.None)
            TideCollar(chest, body, breadth, frog);

        for (int i = 0; i < (crab ? 2 : 4); ++i)
            TideLimb(rig, pose, pelvis, i, crab, frog);
        var radii = frog ? new Vector3(33, 21, 25) :
            new Vector3(31, crab ? 16 : 21, crab ? 21 : 24) * rig.Squash;
        Oval(rig.Head, radii, head, dye.Fur, Mark.PlainHead);
        if (frog)
        {
            float throat = 1.4f * Sin(3.65f * time) + 3.1f * rig.Mouth + 2 * beat;
            Oval(At(0, -11, 4), new(27, 12 + throat, 18), head, dye.Cream);
            if (anime) FrogLily(rig, time, rest);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            if (crab || frog) TideEye(rig, pose, s, crab, time, rest, beat);
            else
            {
                AxolotlGill(rig, s, time, phase, travel, rest, beat);
                Eye(rig, pose, radii, s);
            }
        }
        TideSmile(rig, radii, frog, crab);
    }

    void TideCollar(Vector3 chest, Quaternion q, float breadth, bool frog)
    {
        Vector3 At(float x, float y, float z) => chest + Transform(new Vector3(x, y, z), q);
        float radius = breadth + 1;
        if (Shirt)
        {
            Oval(At(0, 2, 4), new(radius, 3.3f, 21), q, rib);
            return;
        }
        float y = frog ? 3 : -1;
        Oval(At(0, y, 3), new(radius, 6, 22), q, wool);
        Oval(At(0, y - 2, 3), new(radius + .45f, 1.1f, 22.5f), q, Linen);
        var knot = At(.66f * radius, y - 1, 19);
        var end = At(radius, y - 14, 12);
        Stroke(knot, end, 5, 4.1f, wool);
        Stroke(Lerp(knot, end, .71f), Lerp(knot, end, .81f), 4.6f, 4.5f, Linen);
        Oval(knot, new(6, 5, 5), q, rib);
    }

    void TideLimb(Skeleton rig, Pose pose, Vector3 pelvis, int i, bool crab, bool frog)
    {
        var q = rig.BodyRotation;
        int s = (i & 1) == 0 ? -1 : 1;
        bool fore = i < 2;
        float reach = rig.HandReach(i);
        var foot = rig.Feet[i];
        var root = fore || frog ? rig.Roots[i] : pelvis + Transform(new Vector3(11 * s, 0, -2), q);
        var knee = rig.Knees[i];
        var outward = Transform(UnitX * s, q);
        if (!frog)
        {
            // The shared soft rig supplies the precise target. Give each
            // articulated foreleg one elbow instead of a curling wrist.
            float span = Distance(root, foot);
            var elbow = Lerp(root, foot, .5f) + outward * (fore ? 11 : 14)
                + Transform(new Vector3(0, -4, fore ? -5 : 3), q);
            knee = Lerp(elbow, rig.Elbows[i], reach * .68f);
            knee = Lerp(knee, Lerp(root, foot, .51f), Math.Clamp((span - 40) / 35, 0, .86f));
        }
        float width = crab ? 5.6f : frog ? 6.4f : 4.65f;
        Stroke(root, knee, width + 1.5f, width, dye.Fur);
        if (fore && Shirt) Sleeve(root, knee, width);
        if (!fore && frog)
        {
            var thigh = Lerp(root, knee, .5f) + 4 * outward;
            Oval(thigh, new(12, 14.5f, 14), q * Tilt(s * .46f), dye.Fur);
            Oval(thigh + 11 * outward, new(1.65f, 3.4f, 3.05f), q, Blend(dye.Fur, dye.Cream, .6f));
        }
        Stroke(knee, foot, width * .99f, width * .77f, dye.Fur);
        Shadow(foot, 11, Math.Clamp((21 - foot.Y) / 15, 0, 1) * .28f);
        if (fore && mittens)
        {
            Mitten(knee, foot, crab ? 9 : 7.7f);
            return;
        }
        if (crab)
        {
            HermitPincer(rig, pose, knee, foot, s, reach);
            return;
        }
        int pad = frog ? 0xffad44 : Blend(dye.Fur, dye.Stripe, .19f);
        var palm = q * Quaternion.CreateFromYawPitchRoll(.23f * s, -1.27f * reach, -.22f * s * reach);
        Oval(foot, new(7, 4.95f, 6.2f), palm, pad);
        // Fan the toes in the palm's frame. Their underside turns out as
        // the wrist lifts and disappears naturally on the return stroke.
        for (int toe = -1; toe <= 1; toe++)
        {
            var end = foot + Transform(new Vector3(6.4f * toe, -2, 8.2f - 2 * Abs(toe)), palm);
            Stroke(foot, end, 3.1f, 1.52f, pad);
            Oval(end, new(2.57f, 2.05f, 2.52f), palm, pad);
        }
    }

    void TideEye(Skeleton rig, Pose pose, int s, bool crab, float time, float rest, float beat)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        int rim = earInk >= 0 ? earInk : dye.Fur;
        float height = crab ? 21 + 12 * (earScale - 1) - 9 * rest + 1.7f * beat
            + 1.32f * (1 - rig.Doze) * Sin(3.7f * time + s) : 15 + 7 * (earScale - 1) - 4 * rest;
        float radius = (crab ? 9.4f : 12.6f) * (1 + .4f * (eyeScale - 1));
        var bulb = At(s * (crab ? 18.5f + 2 * earScale : 16.4f), height, crab ? 9 : 8);
        if (crab) Stroke(At(13 * s, 5, 4), bulb, 5, 3.6f * earScale, rim);
        Oval(bulb, new(radius, radius * 1.08f, radius), q, rim);
        var rot = q * Quaternion.CreateFromYawPitchRoll(s * .41f, -.07f, 0);
        Vector3 Lens(float x, float y, float z) => bulb + Transform(new Vector3(x, y, z), rot);
        float open = Math.Clamp(1 - rig.Lid, 0, 1);
        float w = Min(radius * .8f, (crab ? 5.9f : 7.46f) * eyeScale);
        float h = w * 1.07f * open;
        const int ink = 0x301a32;
        if (h < 1.15f)
        {
            float a = pose.Action is Act.Pat or Act.Groom or Act.Purr ? 1.9f : -1.6f;
            var mid = Lens(0, a, radius + .14f);
            for (int side = -1; side <= 1; side += 2)
                Stroke(mid, Lens(side * w * .81f, 0, radius * .88f), 1.22f, .83f, ink | Enamel);
            return;
        }
        Oval(Lens(0, 0, .65f * radius), new(w + 1.85f, h + 1.9f, radius * .53f), rot, Linen);
        var origin = Lens(0, 0, 1.09f * radius);
        gazeOffset = Math.Clamp(pose.Gaze + rig.Focus.X, -1, 1) * .2f;
        starry = pose.Action is Act.Wave or Act.Dance || beat > .65f;
        if (anime)
        {
            Oval(origin, new(w, h, 2.6f), rot, ink | Shine, Mark.Iris);
            return;
        }
        Oval(origin, new(w, h, 2.32f), rot, ink | Enamel);
        Oval(origin + Transform(UnitZ, rot), new(.84f * w, .85f * h, 1.92f), rot, dye.Iris | Enamel);
        var pupil = origin + Transform(new Vector3(w * gazeOffset, -.14f * h * rig.Focus.Y, 2.1f), rot);
        Oval(pupil, new(.65f * w, .69f * h, 1.65f), rot, ink | Enamel);
        Oval(pupil + Transform(new Vector3(-.25f * w, .31f * h, 1.34f), rot),
            new(Min(.26f * w, .37f * h)), rot, 0xfffcf4 | Shine);
        Oval(pupil + Transform(new Vector3(.3f * w, -.29f * h, 1.29f), rot),
            new(.77f), rot, Linen | Shine);
    }

    void TideSmile(Skeleton rig, Vector3 r, bool frog, bool crab)
    {
        var q = rig.HeadRotation;
        Vector3 Skin(float x, float y) => rig.Head + Transform(new Vector3(x, y,
            r.Z * Sqrt(Max(0, 1 - x * x / (r.X * r.X) - y * y / (r.Y * r.Y))) + .3f), q);
        int blush = Blend(dye.Fur, crab ? 0xffc6a1 : 0xff7095, .71f + .29f * rig.Blush);
        for (int s = -1; s <= 1; s += 2)
        {
            var rot = q * Quaternion.CreateFromYawPitchRoll(s * .59f, .17f, 0);
            float cheek = r.X * .61f * s, y = crab ? -1 : -5;
            Oval(Skin(cheek, y), new(5.16f, 2.53f, 1.22f), rot, blush);
            Oval(Skin(cheek + 3.87f * s, y + 3.67f), new(1.58f), rot, dye.Cream);
            Oval(Skin(cheek + 6.29f * s, y + 1.38f), new(.98f), rot, dye.Cream);
            if (frog) Oval(Skin(3.6f * s, 2.64f), new(.9f, 1.23f, .71f), q, dye.Stripe);
        }
        const int line = 0x472239 | Enamel;
        float mouth = crab ? -3.6f : -6.77f;
        if (rig.Mouth > .17f)
        {
            Oval(Skin(0, mouth), new(5, 4.25f * rig.Mouth, 1.4f), q, line);
            Oval(Skin(0, mouth - 2 * rig.Mouth) + Transform(UnitZ, q),
                new(3, 1.5f * rig.Mouth, .98f), q, 0xff8a9e);
        }
        else
        {
            var prev = Skin(-6, mouth + 1.7f);
            for (int i = -2; i <= 3; ++i)
            {
                var next = Skin(2 * i, mouth - 1.3f + i * i / 3f);
                Stroke(prev, next, 1, .97f, line);
                prev = next;
            }
        }
    }

    void FrogLily(Skeleton rig, float time, float rest)
    {
        var q = rig.HeadRotation * Tilt(.08f * Sin(3 * time));
        var center = rig.Head + Transform(new Vector3(0, 21 - 2 * rest, 3), q);
        Oval(center, new(8.12f, 2.19f, 6.41f), q, dye.Stripe);
        for (int i = -1; i <= 1; i++)
            Oval(center + Transform(new Vector3(i * 3.35f, 3.35f, 2), q), new(3, 5.2f, 3),
                q * Tilt(-i * .72f), i == 0 ? 0xffc4df : 0xfa85b1);
        Oval(center + Transform(new Vector3(0, 2.17f, 5), q), new(2.6f), q, 0xffce5c);
    }

    void HermitShell(Skeleton rig, Pose pose, Vector3 center, float phase, float travel, float rest)
    {
        var q = rig.BodyRotation;
        float sway = travel * Sin(phase - .67f);
        var shell = center + Transform(new Vector3(-3 + 2 * sway, 17 - 3 * rest, -19), q);
        var turn = q * Quaternion.CreateFromYawPitchRoll(-.18f, -.14f, -.19f + .11f * sway);
        Vector3 At(float x, float y, float z) => shell + Transform(new Vector3(x, y, z), turn);
        Oval(shell, new(27, 29, 29), turn, 0xb39ae4);
        Oval(At(-6, 3, -18), new(20, 19, 18), turn, 0x9582ce);
        Oval(At(-8, 6, -30), new(11, 11, 10), turn, 0xb8a5ee);
        // Trace the whorl directly on both curved sides of the shell.
        // The line rolls out of view with the shell rather than the camera.
        for (int s = -1; s <= 1; s += 2)
        {
            var prev = At(27 * s, 0, 0);
            for (int j = 1; j <= 34; ++j)
            {
                float t = j / 34f, a = t * 10.85f, r = .87f * t;
                var next = At(27 * s * Sqrt(1 - r * r), 29 * r * Sin(a), 29 * r * Cos(a));
                Stroke(prev, next, 1.3f + .53f * t, 1.33f + .53f * t, 0x7861b2);
                prev = next;
            }
            Oval(At(s * 17, 19, 11), new(3.5f, 2.65f, 3.1f), turn, 0xe6d8ff);
            for (int pair = 0; pair < 3; ++pair)
            {
                int arm = (pair == 0 ? 4 : pair == 1 ? 6 : 2) + (s > 0 ? 1 : 0);
                var tip = rig.Tips[arm];
                var hip = center + Transform(new Vector3(12 * s, -1, 9 - 8 * pair), q);
                var knee = Lerp(hip, tip, .52f) + Transform(new Vector3(s * (17 - 2 * pair), 9, 1), q);
                Shadow(tip, 9, .21f);
                Stroke(hip, knee, 4.58f, 3.75f, dye.Fur);
                Stroke(knee, tip, 3.69f, 2.46f, Blend(dye.Fur, dye.Stripe, .31f));
                Oval(knee, new(4.15f), q, dye.Cream);
                var toe = tip + Transform(new Vector3(s * 2, -4, 1), q);
                toe.Y = Max(1.2f, toe.Y);
                Stroke(tip, toe, 2.45f, 1.2f, dye.Stripe);
            }
        }
    }

    void HermitPincer(Skeleton rig, Pose pose, Vector3 knee, Vector3 tip, int side, float reach)
    {
        float flick = pose.ReducedMotion ? 0 : .08f * (1 - rig.Doze) * Sin(4.12f * pose.Time + side);
        float open = .2f + flick + .39f * reach * (1 - reach) * 4;
        float size = side < 0 ? 1.06f : .92f;
        var q = rig.BodyRotation * Quaternion.CreateFromYawPitchRoll(side * .21f,
            -.25f * reach, side * (.28f - .51f * reach));
        Vector3 At(float x, float y, float z) => tip + Transform(new Vector3(x, y, z) * size, q);
        var basePoint = Lerp(knee, tip, .88f);
        Stroke(basePoint, tip, 6, 7.4f * size, dye.Stripe);
        Oval(tip, new Vector3(9.65f, 8.5f, 8.2f) * size, q, dye.Fur);
        for (int s = -1; s <= 1; s += 2)
        {
            int color = s == side ? dye.Fur : Blend(dye.Fur, dye.Cream, .34f);
            var bend = At(s * (7 + open * 4), 7, 2);
            Stroke(At(s * 4, 2, 0), bend, 5.52f * size, 4.15f * size, color);
            Stroke(bend, At(s * (1.42f + 10 * open), 15, 4), 4.1f * size, 1.44f * size, color);
        }
        Oval(At(-3, 3, 7), new(2.93f, 1.47f, 1.25f), q * Tilt(.47f), dye.Cream);
    }

    void AxolotlGill(Skeleton rig, int side, float time, float phase, float travel, float rest, float beat)
    {
        var q = rig.HeadRotation;
        int pink = earInk >= 0 ? earInk : Blend(dye.Stripe, 0xff4573, .64f);
        int coral = Blend(pink, 0xffdad0, .41f);
        for (int i = 0; i < 3; ++i)
        {
            float flick = .09f * (1 - rig.Doze) * Sin(4.12f * time + side + i) + .16f * travel * Sin(phase - .47f * i);
            float angle = .99f - .72f * i + flick - .46f * rest + .17f * beat;
            var root = rig.Head + Transform(new Vector3(21 * side, 5 - 5 * i, -5), q);
            var axis = Transform(new Vector3(side * Cos(angle), Sin(angle), -.28f - .33f * travel), q);
            var fringe = Transform(new Vector3(-side * Sin(angle), Cos(angle), .08f), q);
            var end = root + axis * ((25 - i * 2) * earScale);
            Stroke(root, end, 4.5f, 2.31f, pink);
            for (int j = 1; j <= 4; ++j)
            {
                var branch = Lerp(root, end, j * .19f);
                float spread = 6.55f - .65f * j;
                for (int s = -1; s <= 1; s += 2)
                    Stroke(branch, branch + (4.5f * axis + s * spread * fringe) * earScale,
                        2.34f, 1.35f, s > 0 ? coral : pink);
            }
            Oval(end, new(2.62f), q, coral);
        }
    }

    void AxolotlFin(Skeleton rig, Pose pose, Vector3 pelvis, float time, float phase, float travel, float rest)
    {
        var q = rig.BodyRotation;
        float turn = pose.ReducedMotion ? 0 : pose.Turn;
        var prev = pelvis;
        float radius = 11;
        // A laterally flattened crest follows the delayed wave along the
        // spine. The basal muscle and the fin share the same centerline.
        for (int i = 1; i <= 13; i++)
        {
            float t = i / 13f;
            float wave = (1 - rest) * (11 * Sin(2.39f * time - 3.14f * t) + 15 * travel * Sin(phase - 3.9f * t));
            float x = t * (wave - 11 * turn + 35 * rest * t);
            float y = t * (-7 + 10 * t + 4 * (1 - rig.Doze) * Cos(2.32f * time - 3 * t));
            var local = new Vector3(x, y, -t * (51 - 24 * rest * t));
            var next = pelvis + Transform(local, q);
            next.Y = Max(4, next.Y);
            var dir = Transform(next - prev, Quaternion.Conjugate(q));
            var rot = q * Quaternion.CreateFromYawPitchRoll(Atan2(dir.X, dir.Z),
                -Atan2(dir.Y, Sqrt(dir.X * dir.X + dir.Z * dir.Z)), 0);
            float height = 4 + 9 * Sin(PI * t);
            Oval(Lerp(prev, next, .5f), new(3.84f - 2 * t, height, dir.Length() * .65f + 3.2f),
                rot, Blend(dye.Stripe, dye.Fur, .27f + .42f * t));
            float width = 11 - 9.84f * t;
            Stroke(prev, next, radius, width, dye.Fur);
            prev = next;
            radius = width;
        }
    }
}
