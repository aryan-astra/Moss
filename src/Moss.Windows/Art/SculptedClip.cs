using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    void PaperClip(Skeleton rig, Pose pose)
    {
        var h = rig.Head;
        var q = rig.HeadRotation;
        var s = rig.Squash;
        Vector3 Head(float x, float y, float z) => h + Transform(new Vector3(x, y, z) * s, q);
        Vector3 Base(float x, float y, float z) =>
            h + Transform(new Vector3(x, y, z) * s, rig.BodyRotation);

        float time = pose.ReducedMotion ? 0 : pose.Time;
        float talk = rig.Mouth;
        if (pose.Action == Act.Speak && !pose.ReducedMotion) talk *= .7f + .3f * Sin(18 * time);
        float bounce = pose.ReducedMotion ? 0 : (1 - rig.Doze) * Sin(2.7f * time);
        float beat = pose.ReducedMotion || !float.IsFinite(pose.Beat) ? 0 : Math.Clamp(pose.Beat, 0, 1);
        float spring = bounce + 2 * talk + 2 * beat;

        // One length of steel. The crown nods with the eyes but the two
        // U-bends stay in the body's frame, keeping the long loop planted.
        const float gauge = 3.3f;
        void Bend(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float flare = 0)
        {
            var previous = a;
            float radius = gauge;
            int steps = Math.Clamp((int)((Distance(a, b) + Distance(b, c) + Distance(c, d)) * .59f), 8, 36);
            for (int k = 1; k <= steps; k++)
            {
                float t = (float)k / steps, v = 1 - t;
                var point = v * v * (v * a + 3 * t * b) + t * t * (3 * v * c + t * d);
                float next = gauge + flare * t * t * t;
                Stroke(previous, point, radius, next, dye.Fur);
                previous = point;
                radius = next;
            }
        }
        var leftEye = Head(-14, 17.5f, 0);
        var rightEye = Head(13, 14.5f, 0);
        var crown = Head(1, 45, -3);
        Bend(leftEye, Head(-14, 34, -1), Head(-11, 45, -3), crown);
        Bend(crown, Head(14, 45, -3), Head(14, 32, -2), rightEye);
        var heel = Base(2, -28, 6);
        var heelRight = Base(21, -10, 6);
        Bend(leftEye, Head(-14, 3, 0), Base(-20, -28, 5), heel);
        Bend(heel, Base(14, -28, 6), Base(21, -21, 6), heelRight);
        var inner = Base(-5, -3, 10);
        Bend(rightEye, Head(12, 6, 0), Base(11, 2, 6), Base(11, -3, 6));
        Bend(Base(11, -3, 6), Base(11, -15 - talk, 7), Base(-5, -15 - talk, 10), inner);
        Shadow(heel, 36 * s.X, .53f);

        // When a gesture begins, unwind the two free ends into the rig's
        // actual palm positions. In a grip the caps swell to meet the object.
        Span<Vector3> tips = stackalloc Vector3[2];
        Span<Vector3> wrists = stackalloc Vector3[2];
        for (int i = 0; i < 2; ++i)
        {
            int side = i == 0 ? -1 : 1;
            var hand = rig.Feet[i];
            var rest = Base(side * 15.5f, -16, 28);
            float extend = pose.Action switch
            {
                Act.Left or Act.Right or Act.Both or Act.Drag
                    when pose.AimX != 0 || pose.AimY != 0 => rig.HandReach(i),
                Act.Left or Act.Right or Act.Both or Act.Drag or Act.Build or Act.Kick or Act.Pounce
                    or Act.Wave or Act.Groom or Act.Dance or Act.Busy or Act.Pat =>
                    Choreography.Ease(Distance(rest, hand) / 13),
                _ => 0
            };
            var start = i == 0 ? inner : heelRight;
            var end = i == 0 ? Base(-6, 5 + spring, 11) : Base(24, 9 - bounce + beat, 5);
            var tip = tips[i] = Lerp(end, hand, extend);
            var arc = i == 0 ? Base(-5, 1, 10) : Base(21, 2, 6);
            // Swing a high grip around the temple, then return to the target
            // above the eyes. Keep the end itself locked to the fingertip.
            float high = rig.HandReach(i) * Choreography.Ease((hand.Y - h.Y - 9) / 30);
            var outward = Lerp(Transform(new Vector3(side * 18, 0, 9), rig.BodyRotation),
                new Vector3(side * 40, 0, -4), high);
            var elbow = Lerp(arc, Lerp(start, hand, .38f) + outward, extend);
            var wrist = wrists[i] = Lerp(end - 5 * Transform(UnitY, rig.BodyRotation),
                Lerp(elbow, hand, .54f) + outward * .33f + UnitY * (17 * high), extend);
            Bend(start, elbow, wrist, tip, 3.7f * extend);
            if (extend > 0) Shadow(hand, 10, .16f * extend);
        }
        PolishClip();
        ClipPaper(rig, bounce);

        // The open wire has no skull to mark. Measure the two sockets and
        // the crown without including the page or either reaching hand.
        var face = ProjectHead(Head(0, 19, 2));
        var inv = Quaternion.Conjugate(q);
        headRadii = new Vector3(26, 29, 14) * s;
        var amount = StretchAt(h.Y);
        float rx = (Transform(Right * amount, inv) * headRadii).Length();
        float ry = (Transform(Down * amount, inv) * headRadii).Length();
        HeadBounds = new(face.X - rx, face.Y - ry, 2 * rx, 2 * ry);
        ClipEye(rig, pose, leftEye, -1, spring);
        ClipEye(rig, pose, rightEye, 1, spring);

        if (Shirt)
            Oval(Base(3, -12, 7), new Vector3(24, 10, 10) * s, rig.BodyRotation, wool, Mark.Wrap);
        else if (outfit == Outfit.Scarf)
        {
            Oval(Base(3, -5, 7), new Vector3(24, 5, 9) * s, rig.BodyRotation, rib, Mark.Binding);
            var knot = Base(18, -6, 13);
            Stroke(knot, Base(30, -18, 12), 5, 4, wool);
            Stroke(Base(26, -14, 12), Base(27, -15, 12), 4.7f, 4.6f, Linen);
            Oval(knot, new(5.7f), q, wool);
        }
        if (mittens)
            for (int i = 0; i < 2; ++i) Mitten(wrists[i], tips[i], 8);
    }

    // A ruled sheet is a row of parallel strips. Project each strip once
    // and recover paper coordinates at each covered sample. The ink follows
    // the curl, including the sliver seen from behind in a side view.
    void ClipPaper(Skeleton rig, float bounce)
    {
        var q = rig.BodyRotation;
        var s = rig.Squash;
        Vector3 Screen(Vector3 p)
        {
            p = Deform(p, StretchAt(p.Y));
            var xy = Project(p);
            return new(xy.X * scale, xy.Y * scale, Dot(p, Toward));
        }
        Vector3 Edge(float t)
        {
            float v = 1 - t;
            var end = new Vector3(-22 - 20 * t + bounce * v, -30 + (46 - rig.Doze * 8) * v * v,
                -19 + 43 * t * t * t + 2 * v * bounce);
            return rig.Head + Transform(end * s, q);
        }
        var start = Edge(0);
        var a = Screen(start);
        var across = Screen(start + Transform(new Vector3(69, 0, 5) * s, q)) - a;
        const int count = 18;
        for (int k = 0; k < count; ++k)
        {
            var b = Screen(Edge((k + 1f) / count));
            var along = b - a;
            float det = across.X * along.Y - across.Y * along.X;
            if (Abs(det) > .001f)
            {
                var min = Min(a, b) + Min(Zero, across);
                var max = Max(a, b) + Max(Zero, across);
                int x0 = Math.Max(1, (int)min.X), x1 = Math.Min(width - 2, (int)max.X);
                int y0 = Math.Max(1, (int)min.Y), y1 = Math.Min(width - 2, (int)max.Y);
                for (int row = y0; row <= y1; row++)
                for (int col = x0; col <= x1; col++)
                {
                    float x = col + .5f - a.X, y = row + .5f - a.Y;
                    float v = (across.X * y - across.Y * x) / det;
                    if (v is < 0 or > 1) continue;
                    float u = (along.Y * x - along.X * y) / det;
                    if (u is < 0 or > 1) continue;
                    int i = row * width + col;
                    float d = a.Z + u * across.Z + v * along.Z;
                    if (d <= depth[i]) continue;
                    float t = (k + v) / count, line = 7 * t;
                    int paper = Blend(0xfffce1, 0xd4cfae, .52f * Sin(PI * t) + .28f * u);
                    float ink = .95f - 12 * Abs(line - Round(line));
                    paper = Blend(paper, 0x8698ae, .69f * ink);
                    paper = Blend(paper, 0xe2928e, .7f - 45 * Abs(u - .14f));
                    float edge = Min(Min(u, 1 - u), Min(t, 1 - t));
                    depth[i] = d;
                    paint[i] = Blend(paper, 0x8e8b72, 1 - 72 * edge) | Solid;
                    left = Math.Min(left, col);
                    right = Math.Max(right, col);
                    top = Math.Min(top, row);
                    bottom = Math.Max(bottom, row);
                }
            }
            a = b;
        }
    }

    // Before adding the page or eyes, reflect a broad window and a narrow
    // strip of sky across the continuous depth surface of the bent rod.
    void PolishClip()
    {
        int edge = Blend(dye.Stripe, 0x191932, .45f);
        int light = Blend(dye.Cream, 0xffffff, .65f);
        for (int y = top; y <= bottom; ++y)
        for (int x = left; x <= right; ++x)
        {
            int i = y * width + x;
            float d = depth[i];
            if (d == Far) continue;
            float dx = Slope(i, 1, d) * scale, dy = Slope(i, width, d) * scale;
            float z = 1 / Sqrt(1 + dx * dx + dy * dy);
            float reflection = (.71f * dx + .75f * dy) * z;
            int steel = Blend(edge, dye.Stripe, 1.6f * z);
            steel = Blend(steel, dye.Fur, (.36f + reflection) * 2.3f);
            steel = Blend(steel, light, 1.25f - Abs(reflection - .32f) * 5);
            paint[i] = Blend(steel, dye.Cream, .54f - Abs(reflection + .65f) * 4) | Enamel;
        }
    }

    void ClipEye(Skeleton rig, Pose pose, Vector3 anchor, int side, float spring)
    {
        var q = rig.HeadRotation;
        float r = 11.7f * (1 + .55f * (eyeScale - 1));
        float open = Math.Clamp(1 - rig.Lid, 0, 1);
        var center = anchor + Transform(UnitZ * 5, q);
        Vector3 Eye(float x, float y, float z) => center + Transform(new Vector3(x, y, z) * r, q);
        const int ink = 0x161425 | Enamel;
        Oval(center, new Vector3(1, 1.055f, .86f) * r, q, Blend(dye.Stripe, 0x201f39, .55f) | Solid);
        Oval(Eye(0, 0, -.2f), new Vector3(.94f, .99f, .79f) * r, q, dye.Stripe);
        Oval(Eye(0, 0, -.51f), new Vector3(.69f, .72f, .55f) * r, q, dye.Fur);
        Oval(Eye(0, .025f, .1f), new Vector3(.94f, .99f, .84f) * r, q, dye.Fur);
        if (open > .1f)
        {
            Oval(Eye(0, .025f, .32f), new Vector3(.86f, .91f * open, .73f) * r, q, 0xfffefc | Solid);
            float look = Math.Clamp(pose.Gaze + rig.Focus.X, -1, 1);
            float rise = .09f - .2f * rig.Focus.Y;
            var rot = q * Quaternion.CreateFromYawPitchRoll(.36f * look - .09f * side, -rise * open, 0);
            var lens = Eye(0, .025f, .32f) + Transform(UnitZ * (.72f * r), rot);
            float w = .51f * r, height = w * 1.08f * open;
            if (anime)
            {
                gazeOffset = 0;
                starry = pose.Action is Act.Wave or Act.Dance || spring > 2;
                Oval(lens, new(w, height, 2.1f), rot, ink | Shine, Mark.Iris);
            }
            else
            {
                Vector3 At(float x, float y, float z) =>
                    lens + Transform(new Vector3(w * x, height * y, z), rot);
                Oval(lens, new(w, height, 1.78f), rot, ink);
                Oval(At(0, -.02f, .62f), new(.9f * w, .91f * height, 1.52f), rot, dye.Iris | Enamel);
                Oval(At(0, .06f, 1.17f), new(.74f * w, .74f * height, 1.41f), rot, ink);
                Oval(At(-.32f, .4f, 2.3f), new(Min(.3f * w, .36f * height)), rot, 0xffffff | Shine);
                Oval(At(.34f, -.35f, 2.37f), new(.128f * height), rot, 0xd1eaff | Shine);
            }
        }
        else
        {
            float smile = pose.Action is Act.Purr or Act.Pat or Act.Groom ? 1 : -1;
            var last = Eye(-.65f, 0, .76f);
            for (int i = 1; i <= 8; i++)
            {
                float x = (i - 4) * .25f, bulge = 1 - x * x;
                var point = Eye(.65f * x, .18f * bulge * smile, .76f + .21f * bulge);
                Stroke(last, point, 1.3f, 1.3f, ink);
                last = point;
            }
        }

        // A thick heel and a tapered end let the two brows cock independently.
        int brow = earInk >= 0 ? earInk | Enamel : ink;
        float lift = spring + side * (pose.Gaze * 2 + rig.Ear * 6) - 2 * rig.Doze;
        Vector3 Brow(float t) => Eye(side * earScale * (1.53f * t - .76f),
            1.12f + lift / r + earScale * (1.64f * t * (1 - t) - (.22f + .18f * side) * t),
            .49f + .25f * Sin(PI * t));
        var previous = Brow(0);
        float radius = 2.55f * earScale;
        for (int j = 1; j <= 9; ++j)
        {
            float t = j / 9f;
            var next = Brow(t);
            float size = earScale * (2.55f - 1.86f * t * t);
            Stroke(previous, next, radius, size, brow);
            previous = next;
            radius = size;
        }
    }
}
