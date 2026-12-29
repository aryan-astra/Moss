using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    void SoftBody(Skeleton rig, Pose pose)
    {
        var h = rig.Head;
        var q = rig.HeadRotation;
        var s = rig.Squash;
        Shadow(h - UnitY * (24 * s.Y), 45 * s.X, .45f);
        if (pet == Species.Bean)
        {
            Hood(rig, pose);
            var face = h + Transform(new Vector3(0, -3, 15) * s, q);
            var radii = new Vector3(27, 22, 21) * s;
            Oval(face, radii, q, dye.Cream, Mark.Foot);
            SoftFace(rig, pose, face, radii);
            for (int i = 0; i < 2; i++) BeanArm(rig, pose, i);
        }
        else
        {
            for (int i = 0; i < rig.Arms.Length; i++) Tentacle(rig, i, pose.Travel == TravelMode.Grip);
            var radii = new Vector3(32, 29, 28) * s;
            Oval(h, radii, q, dye.Fur, Mark.Head);
            SoftFace(rig, pose, h, radii);
        }
    }

    void BeanArm(Skeleton rig, Pose pose, int i)
    {
        var hand = rig.Feet[i];
        Shadow(hand, 18, .11f);
        int side = i == 0 ? -1 : 1;
        var shoulder = rig.Head + Transform(new Vector3(side * 18, -15, 14) * rig.Squash, rig.BodyRotation);
        float reach = rig.HandReach(i);
        var arm = hand - shoulder;
        float lift = Math.Clamp((arm.Y - 7) / 22, 0, 1);
        shoulder = Lerp(shoulder, rig.Roots[i], Max(reach, lift));
        // For a straight tap the two wrists meet under the chin. Let the
        // elbows open to the sides instead of passing over the cheeks.
        float tap = Choreography.Ease((Dot(arm, Transform(UnitZ, rig.BodyRotation)) - 16) / 14);
        var bend = Transform(new Vector3(side * 7, -5, 2), rig.BodyRotation);
        var elbow = Lerp(Lerp(shoulder, hand, .5f) + bend * Max(lift, tap), rig.Knees[i], reach);

        // Overlap three soft lobes across the elbow. Each carries the
        // hood's local grain, with a gentle taper into the cream palm.
        var upper = Lerp(shoulder, elbow, .74f);
        var wrist = Lerp(elbow, hand, .32f);
        Tuft(shoulder, upper, 9.2f, dye.Fur);
        Tuft(upper, wrist, 8.2f, dye.Fur);
        Tuft(wrist, hand, 7.15f, Blend(dye.Fur, dye.Cream, .16f));
        if (mittens) Mitten(wrist, hand, 9.2f);
        else PawTip(rig, pose, i, wrist, 8.4f, dye.Cream);

        void Tuft(Vector3 a, Vector3 b, float radius, int color)
        {
            var axis = b - a;
            float length = axis.Length();
            if (length < .01f) return;
            Oval((a + b) * .5f, new(radius, .5f * length + .84f * radius, radius),
                CuffRotation(axis / length), color, Mark.Ear);
        }
    }

    void Hood(Skeleton rig, Pose pose)
    {
        var q = rig.HeadRotation;
        var s = rig.Squash;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z) * s, q);
        int moss = dye.Fur;
        Oval(rig.Head, new Vector3(37, 31, 30) * s, q, moss, Mark.Hood);

        // Bury the tufts in the hood so only a shallow scallop breaks the
        // silhouette. The back stays a single curved surface as Moss turns.
        for (int i = 0; i < 12; i++)
        {
            float a = MathF.Tau * i / 12 + .065f * Sin(i * 7);
            var (y, x) = SinCos(a);
            int shade = Blend(moss, dye.Stripe, .06f - .16f * y);
            shade = Blend(shade, 0xffe362, .12f * y);
            Oval(At(26 * x, 21 * y, 3 * Cos(i * 4)), new Vector3(13, 11.7f, 12) * s, q, shade, Mark.Ear);
        }
        for (int i = 0; i < 5; i++)
        {
            float a = .45f + .56f * i;
            Oval(At(23 * Cos(a), 19 * Sin(a), 14), new Vector3(11.5f, 9.6f, 10.8f) * s, q,
                Blend(moss, 0xffe362, .16f * Sin(a)), Mark.Ear);
        }

        float sway = 0;
        if (!pose.ReducedMotion)
        {
            sway = .09f * Sin(3 * pose.Time) + .1f * Sin(pose.Phase) + rig.Ear - .3f * pose.Turn;
            sway += rig.Doze * (.038f * Sin(1.55f * pose.Time - .48f) - sway);
        }
        var joint = At(-7 * sway, 38, 1);
        Stroke(At(1, 26, 0), joint, 2.1f, 1.5f, 0x697d2c);
        for (int side = -1; side <= 1; side += 2)
        {
            float angle = (side == -1 ? -.3f : .86f) + sway + side * .45f * (s.Y - 1);
            var blade = q * Tilt(angle);
            float length = earScale * (side == -1 ? 30 : 27);
            Vector3 Leaf(float t, float y, float z) =>
                joint + Transform(new Vector3(side * length * t, y, z), blade);
            int green = earInk >= 0 ? earInk : side == -1 ? 0xb7cd43 : 0xa7c938;
            Oval(Leaf(.5f, 0, 0), new(length * .48f, 7.1f, 3.8f), blade, green, Mark.Ear);
            Stroke(Leaf(.78f, 0, 0), Leaf(1.04f, .4f, 0), 3.05f, .75f, green);
            Stroke(joint, Leaf(.37f, 0, 3.7f), 1.45f, .84f, 0x708632);
            Stroke(Leaf(.37f, 0, 3.7f), Leaf(.78f, 0, 3), .84f, .42f, 0x819834);
            Stroke(Leaf(.44f, 0, 3.7f), Leaf(.58f, 4.3f, 3), .68f, .3f, 0x859931);
            Stroke(Leaf(.54f, 0, 3.7f), Leaf(.65f, -3.8f, 3), .62f, .3f, 0x859931);
            Stroke(Leaf(.34f, 4, 2.8f), Leaf(.42f, 4.7f, 2.85f), .78f, .59f, 0xffec92);
        }
    }

    void SoftFace(Skeleton rig, Pose pose, Vector3 center, Vector3 radii)
    {
        bool bean = pet == Species.Bean;
        var q = rig.HeadRotation;
        var s = rig.Squash;
        Vector3 At(float x, float y, float offset = 0)
        {
            x *= s.X;
            y *= s.Y;
            float z = radii.Z * Sqrt(Max(0, 1 - x * x / (radii.X * radii.X) - y * y / (radii.Y * radii.Y)));
            return center + Transform(new Vector3(x, y, z + offset), q);
        }

        int ink = 0x301d2b | Enamel;
        float y = bean ? 2.4f : -.8f;
        float eye = bean ? 11.1f : 13.4f;
        float open = Math.Clamp(1 - rig.Lid, 0, 1);
        for (int side = -1; side <= 1; side += 2)
        {
            var rot = q * Quaternion.CreateFromAxisAngle(UnitY, side * .38f);
            float blush = rig.Blush;
            if (bean || !anime && blush > 0)
                Oval(At((bean ? 17.4f : 18) * side, bean ? -3.8f : -7, .35f),
                    new Vector3(4.7f + blush, 2.3f + blush, 1) * s, rot,
                    Blend(bean ? 0xffaa82 : dye.Fur, 0xff8096, blush));
            if (anime)
            {
                AnimeEye(rig, pose, center, radii, side);
                continue;
            }
            float x = side * eye + .55f * pose.Gaze;
            float half = eyeScale * (bean ? 5.1f : 6.3f) * open * s.Y;
            if (half < 1.2f)
            {
                float arc = pose.Action is Act.Purr or Act.Groom or Act.Pat ? 1.65f : -1.35f;
                var mid = At(x, y + arc, .7f);
                Stroke(At(x - 4.3f, y, .7f), mid, .85f, 1.2f, ink);
                Stroke(mid, At(x + 4.3f, y, .7f), 1.2f, .85f, ink);
                continue;
            }
            var origin = At(x, y);
            Vector3 Eye(float u, float v, float w) => origin + Transform(new Vector3(u, v, w), rot);
            float wide = eyeScale * (bean ? 3.65f : 4.75f);
            Oval(origin, new(wide, half, 2.5f), rot, ink);
            if (pose.Action == Act.Dizzy && pose.Progress is > .045f and < .77f && half > 2)
            {
                var start = Eye(0, 0, 2.65f);
                float phase = pose.ReducedMotion ? 0 : -MathF.Tau * pose.Progress;
                for (int j = 1; j <= 20; j++)
                {
                    float a = .42f * j + phase;
                    float r = .042f * j;
                    var next = Eye(r * wide * Cos(a), r * half * Sin(a), 2.65f - r * r);
                    Stroke(start, next, .88f, .88f, 0xffefd4 | Shine);
                    start = next;
                }
                continue;
            }
            Oval(Eye(0, -.36f * half, 1.2f), new(.77f * wide, .55f * half, 1.1f), rot, dye.Iris | Enamel);
            float look = .85f * Math.Clamp(pose.Gaze + rig.Focus.X, -1, 1);
            float rise = -.13f * half * rig.Focus.Y;
            Oval(Eye(look, .1f * half + rise, 1.7f), new(.81f * wide, .76f * half, 1.25f), rot, ink);
            Oval(Eye(look - 1.1f, .38f * half + rise, 2.75f), new(Min(1.38f, .31f * half)), rot, 0xfff7e7 | Shine);
            Oval(Eye(look + 1.28f, -.32f * half + rise, 2.6f), new(.63f), rot, 0xffe5bd | Shine);
        }

        float mouth = rig.Mouth;
        float my = bean ? -5.6f : -8;
        if (bean) mouth = Max((.56f + .44f * pose.Speech) * (1 - rig.Doze), mouth);
        if (mouth > .15f)
        {
            var origin = At(0, my);
            var rot = q * Quaternion.CreateFromAxisAngle(UnitX, .24f);
            Oval(origin, new(4.1f + mouth, 5.6f * mouth, 1.6f), rot, ink);
            if (bean)
                Stroke(At(-4.3f, my + 1.5f, .8f), At(4.3f, my + 1.5f, .8f), 1.2f, 1.2f, ink);
            Oval(origin + Transform(new Vector3(0, -2.25f * mouth, 1.25f), rot),
                new(3.2f, 2.05f * mouth, .85f), rot, 0xff8587);
        }
        else
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var corner = At(2.2f * side, my - .6f, .5f);
                Stroke(At(0, my - 1, .5f), corner, 1, .94f, ink);
                Stroke(corner, At(3.7f * side, my + .85f, .5f), .94f, .76f, ink);
            }
        }
    }

    void Tentacle(Skeleton rig, int index, bool climbing)
    {
        Vector3 root = rig.Arms[index], elbow = rig.Elbows[index], wrist = rig.Wrists[index], tip = rig.Tips[index];
        if (index < 2 && mittens) Mitten(wrist, tip, 7.6f);
        if (!climbing) Shadow(wrist, 14, .22f);
        var previous = root;
        float stretch = rig.HandReach(index) * Math.Clamp((Distance(root, tip) - 34) / 36, 0, 1);
        float radius = 10.5f;
        // A single tangent at each moving joint keeps the taper continuous
        // as each arm plants, uncurls and pushes off the ground.
        for (int part = 0; part < 3; part++)
        {
            Vector3 a = part == 0 ? root : part == 1 ? elbow : wrist;
            Vector3 b = part == 0 ? elbow : part == 1 ? wrist : tip;
            Vector3 from = part < 2 ? root : elbow;
            Vector3 to = part == 0 ? wrist : tip;
            for (int j = 1; j <= 6; j++)
            {
                float u = j / 6f;
                float t = (part + u) / 3;
                var point = Lerp(a, b, u * u * (3 - 2 * u)) +
                    .5f * u * (1 - u) * ((1 - u) * (b - from) - u * (to - a));
                float r = 10.5f - 4.6f * t * t - 3.1f * stretch * Sin(PI * t);
                int color = Blend(dye.Fur, dye.Cream, .28f * t * t);
                Stroke(previous, point, radius, r, color);
                // Only the little upturned pads reveal their suckers.
                if (part == 2 && j is 2 or 5 && tip.Y > wrist.Y + 5 && (climbing || index < 2)
                    && !(mittens && index < 2))
                {
                    var pad = point + Toward * (r - .38f);
                    Oval(pad, new(1.62f), Quaternion.Identity, dye.Cream);
                    Oval(pad + Toward, new(.82f), Quaternion.Identity, 0xff9eb8);
                }
                previous = point;
                radius = r;
            }
        }
    }
}
