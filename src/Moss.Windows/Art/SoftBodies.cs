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
            for (int i = 0; i < 2; i++)
            {
                var hand = rig.Feet[i];
                Shadow(hand, 18, .11f);
                var cuff = h + Transform(new Vector3(i == 0 ? -17 : 17, -16, 14) * s, rig.BodyRotation);
                Stroke(cuff, hand, 8.8f, 7.7f, dye.Fur);
                Oval(hand, new(8.4f, 8.8f, 8.7f), rig.BodyRotation, dye.Cream, Mark.Foot);
            }
        }
        else
        {
            for (int i = 0; i < rig.Arms.Length; i++) Tentacle(rig, i);
            var radii = new Vector3(32, 29, 28) * s;
            Oval(h, radii, q, dye.Fur, Mark.Head);
            SoftFace(rig, pose, h, radii);
        }
    }

    void Hood(Skeleton rig, Pose pose)
    {
        var q = rig.HeadRotation;
        var s = rig.Squash;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z) * s, q);
        int moss = dye.Fur;
        Oval(rig.Head, new Vector3(36, 30, 29) * s, q, moss, Mark.Ear);

        // Stagger the tufts around the hood in local space so the scalloped
        // fringe, crown and back all roll and squash with the same surface.
        for (int row = -1; row <= 1; row++)
        {
            int count = row == 0 ? 18 : 15;
            for (int i = 0; i < count; i++)
            {
                float a = Tau * (i + .44f * row) / count;
                float radius = 8.7f + 1.25f * Sin(i * 9 + row);
                float x = (row == 0 ? 30 : 24) * Cos(a);
                float y = (row == 0 ? 24 : 20) * Sin(a);
                float z = 16 * row + 1.7f * Cos(7 * a);
                int shade = Blend(moss, dye.Stripe, .18f - .23f * Sin(a) + .09f * Sin(i * 4));
                shade = Blend(shade, 0xffe362, .22f * Sin(a));
                Oval(At(x, y, z), new Vector3(radius, radius * .96f, radius) * s, q, shade, Mark.Ear);
            }
        }
        for (int i = 0; i < 7; i++)
        {
            float a = i * Tau / 7;
            Oval(At(13 * Cos(a), 11 * Sin(a), -23), new Vector3(9, 9, 8) * s, q,
                Blend(moss, dye.Stripe, .18f - .19f * Sin(a)), Mark.Ear);
        }

        float sway = pose.ReducedMotion ? 0 :
            .09f * Sin(3 * pose.Time) + .1f * Sin(pose.Phase) + rig.Ear - .3f * pose.Turn;
        var joint = At(-7 * sway, 38, 1);
        Stroke(At(1, 26, 0), joint, 2.1f, 1.5f, 0x697d2c);
        for (int side = -1; side <= 1; side += 2)
        {
            float angle = (side == -1 ? -.3f : .86f) + sway + side * .45f * (s.Y - 1);
            var blade = q * Tilt(angle);
            float length = side == -1 ? 30 : 27;
            Vector3 Leaf(float t, float y, float z) =>
                joint + Transform(new Vector3(side * length * t, y, z), blade);
            int green = side == -1 ? 0xb7cd43 : 0xa7c938;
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
            if (bean)
                Oval(At(17.4f * side, -3.8f), new Vector3(4.7f, 2.3f, .95f) * s, rot, 0xffaa82);
            float x = side * eye + 1.4f * pose.Gaze;
            float half = (bean ? 5.1f : 6.3f) * open * s.Y;
            if (half < 1.2f)
            {
                float arc = pose.Action is Act.Purr or Act.Groom ? 1.35f : -1.35f;
                var mid = At(x, y + arc, .7f);
                Stroke(At(x - 4.3f, y, .7f), mid, .85f, 1.2f, ink);
                Stroke(mid, At(x + 4.3f, y, .7f), 1.2f, .85f, ink);
                continue;
            }
            var origin = At(x, y);
            Vector3 Eye(float u, float v, float w) => origin + Transform(new Vector3(u, v, w), rot);
            float wide = bean ? 3.65f : 4.75f;
            Oval(origin, new(wide, half, 2.5f), rot, ink);
            Oval(Eye(0, -.36f * half, 1.2f), new(.77f * wide, .55f * half, 1.1f), rot, dye.Iris | Enamel);
            Oval(Eye(0, .13f * half, 1.7f), new(.81f * wide, .76f * half, 1.25f), rot, ink);
            Oval(Eye(-1.1f, .38f * half, 2.75f), new(Min(1.38f, .31f * half)), rot, 0xfff7e7 | Shine);
            Oval(Eye(1.28f, -.32f * half, 2.6f), new(.63f), rot, 0xffe5bd | Shine);
        }

        float mouth = rig.Mouth;
        float my = bean ? -5.6f : -8;
        if (bean && pose.Action != Act.Sleep) mouth = Max(.56f, mouth);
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

    void Tentacle(Skeleton rig, int index)
    {
        Vector3 root = rig.Arms[index], elbow = rig.Elbows[index], wrist = rig.Wrists[index], tip = rig.Tips[index];
        Shadow(elbow, 17, .24f);
        Shadow(wrist, 14, .28f);
        Shadow(tip, 9, .19f);
        var up = Transform(UnitY, rig.BodyRotation);
        var across = Normalize(Cross(root - rig.Head, up));
        var previous = root;
        Vector3? underside = null;
        int lining = Blend(dye.Fur, dye.Cream, .58f);
        float radius = 9.8f;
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
                float r = 9.8f - 6 * t;
                int color = Blend(dye.Fur, dye.Cream, .17f * t * t);
                Stroke(previous, point, radius, r, color);
                if (part > 0)
                {
                    // Roll the inner skin along with the curl. The cups are
                    // tangent to the arm, with a raised rim around each pit.
                    var tangent = Normalize(point - previous);
                    var normal = Normalize(Cross(tangent, across));
                    if (float.IsFinite(normal.X))
                    {
                        float twist = (index % 2 == 0 ? 1 : -1) * (1.2f - .85f * t);
                        normal = normal * Cos(twist) + Cross(tangent, normal) * Sin(twist);
                        var inner = point + .72f * r * normal;
                        if (underside is Vector3 prior)
                            Stroke(prior, inner, radius * .35f, r * .35f, lining);
                        underside = inner;
                        if (j % 3 == 0) Sucker(point, tangent, normal, r);
                    }
                    else underside = null;
                }
                previous = point;
                radius = r;
            }
        }
    }

    void Sucker(Vector3 center, Vector3 tangent, Vector3 normal, float radius)
    {
        var y = Cross(normal, tangent);
        var rot = Quaternion.CreateFromRotationMatrix(new Matrix4x4(
            tangent.X, tangent.Y, tangent.Z, 0, y.X, y.Y, y.Z, 0, normal.X, normal.Y, normal.Z, 0, 0, 0, 0, 1));
        float w = radius * .45f;
        var cup = center + radius * normal;
        Oval(cup, new(w, w, 1), rot, dye.Cream);
        Oval(cup + .78f * normal, new(.56f * w, .56f * w, .36f), rot, Blend(dye.Stripe, 0xff888b, .54f));
    }
}
