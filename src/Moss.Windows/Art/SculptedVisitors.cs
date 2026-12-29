using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    Palette VisitorPalette() => breed switch
    {
        "quire" => new(0xffebcf, 0xd76c65, 0xfffaf1, 0x376179),
        "vesper" => new(0x57c6af, 0x27485e, 0xffefcc, 0xd69743),
        "nib" => new(0x829fc4, 0x38486c, 0xfff1d9, 0x46979e),
        "possum" => new(0x99a6bb, 0x343047, 0xfff3de, 0x7397ad),
        "otter" => new(0xb66b42, 0x583036, 0xffe3b6, 0x86bcaf),
        "bao" => new(0xf4a449, 0x844027, 0xffdc88, 0x996043),
        _ => new(0xd98b43, 0x64322c, 0xfff0cd, 0xd99b36)
    };

    void Visitor(Skeleton rig, Pose pose)
    {
        bool small = breed is "nib" or "possum", quire = breed == "quire";
        float time = pose.ReducedMotion ? 0 : pose.Time;
        float phase = pose.ReducedMotion ? 0 : pose.Phase;
        float beat = pose.Listening && !pose.ReducedMotion ? pose.Beat * (1 - rig.Doze) : 0;
        float flight = pose.ReducedMotion ? 0 : rig.Flight;
        if (breed == "bao")
        {
            Bao(rig, pose, time, beat);
            return;
        }
        float shadow = small ? 25 : 32;
        Shadow(rig.Hip, shadow, .22f);
        Shadow(rig.Chest, shadow, .19f);
        Shadow(rig.Head, shadow * .81f, .13f);
        for (int i = Wings ? 2 : 0; i < 4; i++)
        {
            var foot = rig.Feet[i];
            Shadow(foot, 12, .19f * Math.Clamp((22 - foot.Y) / 15, 0, 1));
            if (foot.Y < 11) Shadow(foot, 7, .2f * Math.Clamp((11 - foot.Y) / 5, 0, 1));
        }

        if (Wings)
        {
            VisitorFlier(rig, pose, quire, flight, phase, time, beat);
            Neckwear(rig);
            if (quire) QuireFace(rig, pose, beat);
            else VesperFace(rig, pose, time, beat);
            return;
        }

        VisitorCoat(rig, small);
        for (int i = 0; i < 4; i++) Paw(rig, pose, i);
        Neckwear(rig);
        float pace = pose.ReducedMotion ? 0 : pose.StrideDistance > 0 && pose.TravelWeight >= 0
            ? pose.TravelWeight * (.3f + .7f * Math.Clamp((pose.StrideDistance - 24) / 24, 0, 1))
            : Math.Clamp(pose.Speed / 390, 0, 1);
        if (breed is "possum" or "otter")
        {
            RiversideTail(rig, pose, time, pace, phase, beat);
            if (small) PossumFace(rig, pose, time, beat);
            else
            {
                OtterShell(rig, time, beat);
                OtterFace(rig, pose, time, beat);
            }
        }
        else if (small)
        {
            HarvestTail(rig, pose, time, pace, phase, beat);
            NibFace(rig, pose, beat);
        }
        else
        {
            RingTail(rig, pose, time, pace, phase, beat);
            TamarFace(rig, pose, time, beat);
        }
    }

    // A folded paper facet is planar in world space. Interpolate its depth
    // alongside the existing curved surfaces so the folds can pass behind
    // the neck, cross each other and turn edge-on without a sorting rule.
    void PaperFacet(Vector3 a, Vector3 b, Vector3 c, int color)
    {
        var p = Project(a);
        var q = Project(b);
        var r = Project(c);
        float bx = q.X - p.X, by = q.Y - p.Y, cx = r.X - p.X, cy = r.Y - p.Y;
        float det = bx * cy - by * cx;
        if (Abs(det) < .001f) return;
        int x0 = Math.Max(1, (int)(Min(p.X, Min(q.X, r.X)) * scale));
        int x1 = Math.Min(width - 2, (int)(Max(p.X, Max(q.X, r.X)) * scale));
        int y0 = Math.Max(1, (int)(Min(p.Y, Min(q.Y, r.Y)) * scale));
        int y1 = Math.Min(width - 2, (int)(Max(p.Y, Max(q.Y, r.Y)) * scale));
        float za = Dot(a, Toward), zb = Dot(b - a, Toward), zc = Dot(c - a, Toward);
        float step = 1 / scale, du = cy * step / det, dv = -by * step / det;
        float start = (x0 + .5f) * step - p.X;
        for (int y = y0; y <= y1; y++)
        {
            float row = (y + .5f) * step - p.Y;
            float u = (start * cy - row * cx) / det;
            float v = (row * bx - start * by) / det;
            int index = y * width + x0;
            for (int x = x0; x <= x1; ++x, ++index, u += du, v += dv)
            {
                if (u < -.0001f || v < -.0001f || u + v > 1.0001f) continue;
                float d = za + u * zb + v * zc;
                if (d <= depth[index]) continue;
                depth[index] = d;
                paint[index] = color | layer;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
        }
    }

    void VisitorStar(Vector3 center, Quaternion plane, float radius)
    {
        for (int i = 0; i < 4; i++)
        {
            var axis = i switch { 0 => UnitY, 1 => -UnitY, 2 => UnitX, _ => -UnitX };
            Stroke(center, center + Transform(axis, plane) * radius,
                radius * .39f, .56f, 0xffdc68 | Shine);
        }
    }

    void VisitorFlier(Skeleton rig, Pose pose, bool crane, float flight, float phase, float time, float beat)
    {
        var q = rig.BodyRotation;
        var body = (rig.Hip + rig.Chest) * .5f;
        Vector3 At(float x, float y, float z) => body + Transform(new Vector3(x, y, z), q);
        Oval(body, crane ? new(22, 21, 20) : new(19, 25, 18), q, dye.Fur, Mark.PlainBody);
        Stroke(rig.Chest, rig.Head, crane ? 11 : 16, crane ? 9 : 14, dye.Fur);
        if (crane)
        {
            var seal = At(0, -3, 21);
            var tail = At(0, 13 + 4 * Sin(3 * time) - flight * 12, -43 - flight * 6);
            for (int s = -1; s <= 1; s += 2)
            {
                PaperFacet(At(s * 14, 0, -9), At(0, 13, -11), tail,
                    s < 0 ? dye.Cream : Blend(dye.Fur, dye.Stripe, .27f));
                PaperFacet(At(0, -6, -15), At(s * 14, 0, -9), tail, dye.Fur);
                if (!Shirt) PaperFacet(At(s * 22, 7, 4), At(0, 13, 20), seal, dye.Cream);
            }
            if (outfit == Outfit.None)
            {
                Oval(seal, new(6.7f, 6.5f, 2.7f), q, 0xcb4044 | Enamel);
                VisitorStar(At(0, -3, 23.6f), q, 3.71f);
            }
        }
        else
        {
            // A ruff of down follows the thorax. A pat opens the pollen seed.
            for (int j = 0; j < 8; j++)
            {
                float a = MathF.Tau * j / 8;
                Oval(At(15 * Sin(a), 8 + Cos(2 * a), 15 * Cos(a)), new(7, 7.2f, 7), q, dye.Cream);
            }
            if (!Shirt)
            {
                Oval(At(0, -7, 13), new(11, 12, 5), q, dye.Cream);
                float bloom = pose.Action is Act.Pat or Act.Purr ? Sin(PI * pose.Progress) : 0;
                Oval(At(0, -7, 18), new(5, 5, 2), q, dye.Stripe);
                VisitorStar(At(0, -7, 20), q, 3.5f + 3.2f * bloom);
            }
        }
        for (int i = 0; i < 2; i++)
        {
            if (crane) QuireWing(rig, i, flight, phase, time, beat);
            else VesperWing(rig, i, flight, phase, time, beat);
            var knee = rig.Knees[i + 2];
            var foot = rig.Feet[i + 2];
            Stroke(rig.Roots[i + 2], knee, 5, 3.2f, dye.Fur);
            Stroke(knee, foot, 2.8f, 2.2f, crane ? 0xc67a29 : dye.Stripe);
            var toes = q * Quaternion.CreateFromAxisAngle(UnitX, flight * 1.68f);
            Oval(foot, new(5.1f, 4, 6), toes, Bill);
            for (int j = -1; j <= 1; j++)
                Stroke(foot, foot + Transform(new Vector3(j * 4, -3, 8 - 2 * Abs(j)), toes), 2.7f, 1.67f, Bill);
        }
    }

    void QuireWing(Skeleton rig, int i, float flight, float phase, float time, float beat)
    {
        int s = 2 * i - 1;
        var q = rig.BodyRotation;
        var root = rig.Roots[i];
        var knee = rig.Knees[i];
        var tip = rig.Feet[i];
        float fan = (1 - flight) * (1 - rig.HandReach(i));
        var peak = tip + Transform(new Vector3(s * (3 + 14 * fan),
            fan * (24 + 2 * Sin(time * 3) + 3 * beat) + flight * 4 * Sin(phase - .7f), -5), q);
        var ridge = knee + Transform(new Vector3(5 * s, 3, 6), q);
        var trailing = Lerp(root, tip, .44f) + Transform(new Vector3(2 * s, -5, -14 - flight * 13), q);
        var pleat = Lerp(ridge, peak, .48f);
        var lining = earInk >= 0 ? earInk : 0xfc7068;
        PaperFacet(root, ridge, peak, dye.Cream);
        PaperFacet(root, trailing, peak, dye.Fur);
        PaperFacet(trailing, ridge, root, dye.Stripe);
        PaperFacet(ridge, tip, pleat, dye.Fur);
        PaperFacet(pleat, tip, peak, lining);
        PaperFacet(trailing, tip, peak, Blend(dye.Fur, lining, .51f));
        Stroke(root, knee, 6, 4.9f, dye.Fur);
        Stroke(knee, tip, 4.8f, 3.3f, lining);
        Stroke(pleat, peak, 1.18f, .84f, dye.Stripe);
        if (Shirt) Sleeve(root, knee, 6);
        if (mittens) Mitten(knee, tip, 6.9f);
    }

    void QuireFace(Skeleton rig, Pose pose, float beat)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Vector3 size = new(24, 20, 21);
        Oval(rig.Head, size, q, dye.Fur, Mark.PlainHead);
        var beak = At(0, -6, 38);
        int coral = earInk >= 0 ? earInk : 0xfc7068;
        for (int s = -1; s <= 1; s += 2)
        {
            var corner = At(s * 23, 4, 6);
            PaperFacet(corner, At(0, 21, 0), At(s * 10, 14, 17), dye.Cream);
            PaperFacet(corner, At(0, 21, 0), At(s * 12, 6, -18), Blend(dye.Fur, coral, .18f));
            var tuft = At(s * (4 + 7 * earScale), 15 + (14 + 4 * rig.Ear + beat * 3) * earScale, -8);
            PaperFacet(At(-5 * s, 17, 4), At(s * 9, 15, 2), tuft, coral);
            PaperFacet(At(-5 * s, 17, 4), At(s * 5, 16, -8), tuft, dye.Stripe);
            PaperFacet(At(0, -1, 20), At(s * 6, -6, 18), beak, s < 0 ? 0xffbf40 : Bill);
            PaperFacet(At(0, -11, 18), At(s * 6, -6, 18), At(0, -7 - 6 * rig.Mouth, 36), 0xd55d2f);
            Oval(At(s * 13.9f, -5, 16.2f), new(3.91f, 1.9f, 1.63f), q, Rose);
            Eye(rig, pose, size, s);
        }
    }

    void VesperWing(Skeleton rig, int i, float flight, float phase, float time, float beat)
    {
        int s = i * 2 - 1;
        var q = rig.BodyRotation;
        var hinge = rig.Chest + Transform(new Vector3(11 * s, -4, -12), q);
        // Rotation at the hinge reveals the reverse of the same two lobes.
        // The scalloped lower lobe follows the upstroke a little later.
        float sweep = .29f + .09f * Sin(3 * time) + .12f * beat + flight * .71f * Cos(phase);
        float flap = flight * .91f * Sin(phase - .48f);
        for (int j = 0; j < 2; j++)
        {
            bool upper = j == 0;
            float angle = upper ? .72f + flap : -.46f + .72f * flap - flight * .16f * Cos(phase);
            var axis = q * Quaternion.CreateFromYawPitchRoll(s * (sweep + .16f * j), 0, s * angle);
            Vector3 At(float u, float y, float z) => hinge + Transform(new Vector3(s * u, y, z), axis);
            float reach = upper ? 24 : 20;
            var center = At(reach, 0, 0);
            Oval(center, upper ? new(32, 18.5f, 5) : new(24, 16, 5), axis, dye.Stripe);
            Oval(center, upper ? new(29, 16.2f, 5.55f) : new(21, 14, 5.55f), axis, dye.Fur);
            for (int side = -1; side <= 1; side += 2)
            {
                if (upper)
                {
                    Oval(At(33, 1, 4.7f * side), new(9.9f, 10, 2), axis, dye.Stripe);
                    VisitorStar(At(33, 1, 6.75f * side), axis, 6.83f + .71f * beat);
                    Oval(At(46, 0, 3.55f * side), new(2.53f), axis, dye.Cream);
                    Stroke(At(13, -6, 5 * side), At(27, -10, 4.62f * side), 1.71f, .73f, dye.Cream);
                }
                else
                {
                    Oval(At(31, 0, 4.72f * side), new(4.53f, 5.31f, 1.96f), axis, dye.Cream);
                    Oval(At(21, -6, 4.89f * side), new(2.24f), axis, dye.Cream);
                }
            }
        }
        var root = rig.Roots[i];
        var elbow = rig.Knees[i];
        var tip = rig.Feet[i];
        Stroke(root, elbow, 4.65f, 3.58f, dye.Stripe);
        Stroke(elbow, tip, 3.53f, 3, dye.Stripe);
        if (Shirt) Sleeve(root, elbow, 4.66f);
        if (mittens) Mitten(elbow, tip, 6.2f);
        else Oval(tip, new(5.16f), q, 0xffbe48 | Enamel);
    }

    void VesperFace(Skeleton rig, Pose pose, float time, float beat)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Vector3 skull = new(26, 22, 22);
        Oval(rig.Head, skull, q, dye.Fur, Mark.PlainHead);
        Oval(At(0, -2, 5), new(22.5f, 18.6f, 17.7f), q, dye.Cream);
        VisitorStar(At(0, 13, 18), q, 4.5f);
        int gold = earInk >= 0 ? earInk : 0xffdc82;
        for (int s = -1; s <= 1; s += 2)
        {
            var basePoint = At(s * 8, 17, 0);
            var axis = q * Tilt(-s * (.44f + .2f * beat + .09f * Sin(3 * time + s) + .22f * rig.Ear));
            Vector3 Frond(float u, float y) => basePoint + Transform(new Vector3(u * s, y, 0) * earScale, axis);
            Stroke(basePoint, Frond(3, 23), 1.51f, 1, dye.Stripe);
            for (int j = 0; j < 3; j++)
            {
                float y = 6 + j * 5;
                Stroke(Frond(y * .13f, y), Frond(y * .13f + 5, y + 3), 2.32f, .8f, gold);
                Stroke(Frond(y * .13f, y), Frond(y * .13f - 3, y + 5), 2.16f, .8f, dye.Fur);
            }
            Oval(Frond(3, 23), new(2.95f * earScale), q, gold | Enamel);
            Eye(rig, pose, skull + UnitZ * .74f, s);
            Oval(At(s * 15.3f, -5.46f, 17), new(3.92f, 1.97f, 1.95f), q, Rose);
            Stroke(At(0, -8, 22), At(s * 3.51f, -5.84f, 21.8f), 1.06f, .91f, Nose);
        }
        if (rig.Mouth > .05f)
            Oval(At(0, -8, 21.7f), new(3.26f, 3.6f * rig.Mouth, 1.06f), q, 0x7a3142);
    }

    void VisitorCoat(Skeleton rig, bool small)
    {
        var center = (rig.Hip + rig.Chest) * .5f;
        var q = rig.BodyRotation;
        var spine = rig.Chest - rig.Hip;
        float length = spine.Length();
        var forward = length > .01f ? spine / length : Transform(UnitZ, q);
        var rightAxis = Transform(UnitX, q);
        var vertical = Cross(forward, rightAxis);
        if (vertical.LengthSquared() > .001f)
        {
            vertical = Normalize(vertical);
            rightAxis = Cross(vertical, forward);
            q = Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                rightAxis.X, rightAxis.Y, rightAxis.Z, 0, vertical.X, vertical.Y, vertical.Z, 0,
                forward.X, forward.Y, forward.Z, 0, 0, 0, 0, 1));
        }
        float r = small ? 16.3f : 20.6f;
        Oval(center, new(r, r, length * .5f + r), q, dye.Fur, Mark.PlainBody);
        Stroke(rig.Chest, rig.Head, r * .73f, r * .67f, dye.Fur);
        if (!Shirt)
        {
            var bib = center + Transform(new Vector3(0, -r * .52f, length * .28f), q);
            Oval(bib, new(r * .78f, r * .52f, r + length * .2f), q, dye.Cream);
        }
    }

    static float VisitorTailTurn(Pose pose, float u) => pose.ReducedMotion ? 0 :
        pose.Turn + ((pose.TailTurn ?? pose.Turn) - pose.Turn) * Choreography.Ease(1.38f * u);

    // Carry the full length of each link around the turn, including the
    // part of a low sweep that must run along the floor.
    static Vector3 TailLink(Vector3 from, Quaternion frame, float angle, float lift, float length, float floor)
    {
        var (side, back) = SinCos(angle);
        var (up, flat) = SinCos(lift);
        var delta = Transform(new Vector3(side * flat, up, -back * flat), frame) * length;
        float rise = floor - from.Y;
        if (delta.Y < rise)
        {
            delta.Y = 0;
            float span = Sqrt(Max(0, length * length - rise * rise));
            delta = (delta.LengthSquared() > .00001f ? Normalize(delta) : Transform(-UnitZ, frame)) * span;
            delta.Y = rise;
        }
        return from + delta;
    }

    void HarvestTail(Skeleton rig, Pose pose, float time, float pace, float phase, float beat)
    {
        // Carry the stalk upright even during a roll. The free length
        // swings first and the grip follows the last link of the tail.
        var forward = Transform(UnitZ, rig.BodyRotation);
        float heading = Atan2(forward.X, forward.Z);
        var frame = Quaternion.CreateFromAxisAngle(UnitY, heading);
        var last = rig.Tail[0];
        const int tail = 0xed8994;
        float awake = 1 - rig.Doze;
        for (int i = 1; i <= 8; i++)
        {
            float u = (i - .5f) / 8;
            float wave = awake * (Sin(3.73f * time - 2.1f * u) + .5f * pace * Sin(phase - 3.42f * u));
            float angle = -.45f - 2.75f * u + (.32f * pace + .48f * awake * VisitorTailTurn(pose, u) + .08f * beat) * u + .12f * wave;
            float lift = -.78f + 1.1f * u + .13f * pace + .11f * wave;
            var next = TailLink(last, frame, angle, lift, 6.5f, 3 + 8 * Choreography.Ease(i / 8f));
            Stroke(last, next, 3.01f - .095f * i, 2.93f - .095f * i, tail);
            last = next;
        }
        float sway = awake * (Sin(3.73f * time - 2.53f) + .8f * pace * Sin(phase - 3.83f));
        var axis = Quaternion.CreateFromYawPitchRoll(heading - .38f * awake * VisitorTailTurn(pose, 1) + .18f * sway,
            -.12f * pace, .22f + .13f * sway + .1f * beat);
        var hold = last - Transform(new Vector3(5.5f, -4, 0), axis);
        Vector3 At(float x, float y, float z) => hold + Transform(new Vector3(x, y, z), axis);
        for (int i = 1; i <= 12; ++i)
        {
            float a = i * .71f;
            var next = At(5.5f * Cos(a), -4 + i * .79f, 4.41f * Sin(a));
            Stroke(last, next, 2.23f - .055f * i, 2.19f - .055f * i, tail);
            last = next;
        }
        Stroke(At(0, -10, 0), At(0, 43, 0), 1.28f, .94f, 0xb8782d);
        for (int i = 0; i < 7; i++)
        {
            int s = i % 2 == 0 ? 1 : -1;
            float h = 22 + 3.2f * i;
            var grain = At(3.22f * s, h, 0);
            var husk = axis * Tilt(-s * .82f);
            Oval(grain, new(2.92f, 6.27f, 2.6f), husk, s > 0 ? 0xf0a32a : 0xffcf53);
            Stroke(At(4 * s, h + 1.51f, 0), At(9 * s, h + 7, 0), 1.15f, .54f, 0xffcd66);
        }
        Oval(At(0, 45, 0), new(3, 5.4f, 2.71f), axis, 0xffdf88);
    }

    void NibFace(Skeleton rig, Pose pose, float beat)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Vector3 skull = new(24, 21, 21);
        Oval(rig.Head, skull, q, dye.Fur, Mark.PlainHead);
        int pink = earInk >= 0 ? earInk : 0xf29b9f;
        for (int s = -1; s <= 1; s += 2)
        {
            var pivot = At(s * 14, 13, -4);
            var shell = q * Quaternion.CreateFromYawPitchRoll(.37f * s, -.19f, s * (-.54f + rig.Ear - .21f * beat));
            Vector3 Ear(float x, float y, float z) => pivot + Transform(new Vector3(x, y, z) * earScale, shell);
            Oval(Ear(0, 9, 0), new Vector3(12, 17.6f, 6.8f) * earScale, shell, dye.Fur);
            Oval(Ear(0, 10, 3.2f), new Vector3(9.2f, 13.8f, 4.86f) * earScale, shell, pink);
            Oval(Ear(.3f, 6, 5.49f), new Vector3(6.23f, 7.7f, 3.21f) * earScale, shell, Blend(pink, dye.Cream, .45f));
            Stroke(At(-s, 17, 3), At(s * 6, 23, 0), 4.52f, .97f, Blend(dye.Fur, dye.Cream, .25f));
            Oval(At(s * 6, -8.3f, 17.2f), new(9, 6.7f, 6.5f), q, dye.Cream);
            Oval(At(s * 14.38f, -5.63f, 15), new(3.3f, 1.92f, 2.16f), q, Rose);
            // The whiskers start on the muzzle. From behind they disappear
            // into the cheek instead of being overlaid on the back of the head.
            if (Dot(Transform(UnitZ, q), Toward) > -.18f)
                for (int j = -1; j <= 1; j += 2)
                    Stroke(At(s * 8, -8 + j, 23), At(s * 29, -8 + j * (4 + beat), 21), .76f, .51f, dye.Stripe);
            Stroke(At(0, -9, 24), At(3.61f * s, -10.33f, 23.51f), .81f, .69f, Nose);
            Stroke(At(3.61f * s, -10.33f, 23.51f), At(5.51f * s, -9, 24), .71f, .55f, Nose);
            Eye(rig, pose, skull, s);
        }
        Oval(At(0, -6, 21), new(6.6f, 5.51f, 3.82f), q, dye.Cream);
        Stroke(At(0, -6, 24.82f), At(0, -9, 24), .92f, .82f, Nose);
        Oval(At(0, -5, 25.21f), new(3.92f, 2.65f, 2.71f), q, 0xe57881 | Enamel);
        Oval(At(-1.13f, -4.41f, 27.73f), new(.87f), q, 0xffecdf | Shine);
        if (rig.Mouth > .05f)
            Oval(At(0, -11, 23.63f), new(3.58f, 3.61f * rig.Mouth, 1.45f), q, 0xba5268);
    }

    void RingTail(Skeleton rig, Pose pose, float time, float pace, float phase, float beat)
    {
        var q = rig.BodyRotation;
        var last = rig.Tail[0];
        float radius = 6.4f;
        float low = pose.Action switch
        {
            Act.Lie => Choreography.Ease(pose.Progress * 3),
            Act.Roll or Act.Tumble => Sin(PI * pose.Progress),
            _ => .72f * rig.Seat
        };
        low = Max(low, pose.Resting);
        low += rig.Doze * (1 - low);
        float flick = pose.ReducedMotion ? 0 : (1 - rig.Doze) * (.25f * pose.Twitch - .21f * pose.Push);
        // Tamar carries a high plume at rest, opens the curve at speed
        // and wraps the bands around the haunches when settling.
        for (int i = 1; i <= 18; ++i)
        {
            float t = i / 18f;
            float u = (i - .5f) / 18;
            float tip = Choreography.Ease((u - .54f) / .46f);
            float wave = (1 - rig.Doze) * (Sin(2.88f * time - 3.32f * u) + .62f * pace * Sin(phase - 3.42f * u));
            float angle = -.88f - .18f * u + .42f * pace + .18f * wave +
                (.17f + 1.05f * u) * VisitorTailTurn(pose, u) + .09f * beat * u;
            float lift = .11f + 1.48f * Choreography.Ease(u / .74f) + .41f * tip;
            lift += pace * (-.12f + .66f * u + 1.54f * tip - lift) + .125f * wave + tip * flick;
            angle += low * (-1.28f - 3.21f * u + .16f * tip * wave - angle);
            lift += low * (-.60f * (1 - Choreography.Ease(1.9f * u)) + .72f * tip * flick - lift);
            int fur = (i + 1) / 3 % 2 == 0 ? dye.Stripe : dye.Fur;
            float end = 6.21f + 2.39f * Sin(t * PI);
            var next = TailLink(last, q, angle, lift, 4.45f, end);
            Stroke(last, next, radius - .07f, end, fur);
            radius = end;
            last = next;
        }
    }

    void TamarFace(Skeleton rig, Pose pose, float time, float beat)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Vector3 skull = new(28.5f, 23, 24);
        Oval(rig.Head, skull, q, dye.Fur, Mark.PlainHead);
        int pink = earInk >= 0 ? earInk : 0xec9a79;
        for (int s = -1; s <= 1; s += 2)
        {
            var shell = q * Tilt(s * (-.55f + .47f * rig.Ear - .23f * beat));
            var ear = At(s * 16, 13, -3) + Transform(UnitY * (5.22f * earScale), shell);
            Oval(ear, new Vector3(9.77f, 10.52f, 5.53f) * earScale, shell, dye.Stripe);
            Oval(ear + Transform(UnitZ * (2.74f * earScale), shell),
                new Vector3(6.69f, 7.14f, 4.37f) * earScale, shell, pink);
            var patch = q * Quaternion.CreateFromYawPitchRoll(.53f * s, .07f, -.26f * s);
            Oval(At(s * 13.6f, -1.7f, 16.88f), new(14.2f, 9.8f, 6.52f), patch, dye.Stripe);
            Oval(At(s * 11.71f, 9.29f, 19.52f), new(5.73f, 2.35f, 2.36f), patch, dye.Cream);
            // The closed original-style lid is shallower than the iris.
            // Keep its arc on the surface of the raised cheek patch.
            float depth = 1.49f + (anime ? 0 : 1.4f * rig.Doze);
            Eye(rig, pose, skull + UnitZ * depth, s);
        }
        float sniff = pose.Action == Act.Sniff ? 2.23f * Sin(time * 19) : .66f * Sin(time * 4);
        var nose = At(0, -11 + sniff, 42);
        Stroke(At(0, 7, 21), At(0, -7, 24), 3, 6, dye.Cream);
        Stroke(At(0, -8, 21), nose, 9.64f, 4.62f, dye.Cream);
        if (rig.Mouth > .05f)
            Oval(At(0, -14 - rig.Mouth * 3, 32), new(4.64f, 3.21f * rig.Mouth, 4.4f), q, 0xe57270);
        Oval(nose, new(5.51f, 4.32f, 4.73f), q, Nose);
        Oval(nose + Transform(new Vector3(-1.39f, 1.62f, 3.98f), q), new(1.41f, .71f, .67f), q, 0xffebde | Shine);
    }
}
