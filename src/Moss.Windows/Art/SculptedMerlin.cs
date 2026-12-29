using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    const int WizardSkin = 0xffbd9f;
    const int WizardGold = 0xffda66 | Enamel;

    void Wizard(Skeleton rig, Pose pose)
    {
        var q = rig.BodyRotation;
        var up = Transform(UnitY, q);
        var feet = (rig.Feet[2] + rig.Feet[3]) * .5f;
        var neck = Lerp(rig.Chest, rig.Head, .42f);
        // Bring the hind stride under the upright robe. Retain the step
        // separation and lift, including on a climb or a rolling landing.
        var waist = Lerp(rig.Hip, neck, .84f);
        var hem = waist + up * (Dot(feet - waist, up) - 2.5f);
        var stride = hem + Transform(new Vector3(0, 2.5f, 5), q);
        Shadow(hem, 32, .31f);
        for (int i = 2; i < 4; i++)
        {
            var foot = stride + rig.Feet[i] - feet;
            Shadow(foot, 13, .28f);
            Stroke(Lerp(hem, neck, .45f), foot, 6, 5, dye.Stripe);
            Oval(foot, new(7, 5.8f, 10), q, 0x302243);
        }

        Stroke(neck, rig.Head, 12, 10, dye.Stripe);
        Oval(neck - up * 4, new(19, 8, 16), q, Shirt ? wool : dye.Fur);
        WizardCloth(hem, neck, q, false);
        if (outfit == Outfit.Scarf) Neckwear(rig);
        for (int i = 0; i < 2; i++) WizardArm(rig, pose, neck, i);
        WizardFace(rig, pose);
    }

    // The sleeves hang out to the sides. Unfold the offset on the way to
    // a gesture so the palm lands at the rig's actual contact point.
    void WizardArm(Skeleton rig, Pose pose, Vector3 neck, int i)
    {
        int s = i * 2 - 1;
        float p = pose.Progress;
        float gesture = Choreography.Ease(p * 8) * Choreography.Ease((1 - p) * 8);
        float reach = pose.Action switch
        {
            Act.Left or Act.Right or Act.Both or Act.Drag when pose.AimX != 0 || pose.AimY != 0 =>
                rig.HandReach(i),
            Act.Left when i == 0 => gesture,
            Act.Right when i == 1 => gesture,
            Act.Drag => 1,
            Act.Both or Act.Pat or Act.Pounce or Act.Stretch => gesture,
            Act.Build or Act.Kick or Act.Groom or Act.Wave when i == (pose.Direction < 0 ? 0 : 1) => gesture,
            _ => 0
        };
        var q = rig.BodyRotation;
        var shoulder = neck + Transform(new Vector3(14 * s, -4, 0), q);
        var hang = new Vector3(17 * s, 11 - 6 * rig.Doze, 2);
        var palm = rig.Feet[i] + Transform(hang * (1 - reach), q);
        var elbow = Lerp(shoulder, palm, .48f) + Transform(new Vector3(4 * s, 0, -5), q);
        var forearm = palm - elbow;
        float length = forearm.Length();
        var axis = length > .01f ? forearm / length : -Transform(UnitY, q);
        var wrist = palm - axis * Min(7.5f, length * .54f);
        var cuff = CuffRotation(axis);
        int fabric = Shirt ? wool : dye.Fur;
        Stroke(shoulder, elbow, 8, 8.5f, fabric);
        Stroke(elbow, wrist - axis * 4, 8.5f, 9.1f, fabric);
        if (!Shirt) VisitorStar(Lerp(shoulder, elbow, .47f) + Transform(UnitZ * 8, q), q, 4);
        int binding = outfit == Outfit.Tee ? Linen : Shirt ? rib : dye.Stripe;
        Oval(wrist - axis * 2, new(10.3f, 2.7f, 10.3f), cuff, binding);
        Oval(wrist - axis, new(10.4f, .95f, 10.4f), cuff, Shirt ? trim : WizardGold);
        Oval(wrist, new(9.8f, 1.1f, 9.8f), cuff, 0x101844);
        Stroke(wrist, palm, 3.5f, 4.25f, WizardSkin);
        if (mittens) Mitten(wrist, palm, 5.8f);
        else
        {
            Oval(palm, new(4.9f, 5.6f, 4.5f), cuff, WizardSkin);
            var thumb = Transform(new Vector3(-s * 3.9f, 0, 2.3f), q);
            Stroke(palm + thumb - axis * 2, palm + thumb, 2.1f, 1.95f, WizardSkin);
        }
        Shadow(palm, 9, .14f);
    }

    // Both cones use the same fabric coordinates. Embroider the motifs
    // on the curved surface so they wrap out of sight as the wearer turns.
    void WizardCloth(Vector3 from, Vector3 to, Quaternion q, bool hat)
    {
        float span = Max(20, Distance(from, to));
        float Radius(float t) => hat ? 19 - 14 * t : 29 - 12 * t;
        Vector3 Surface(float angle, float t, float rise = 0)
        {
            var (x, z) = SinCos(angle);
            float pleat = Cos(angle * (hat ? 6 : 10)) * (hat ? .37f : .86f) * (1 - t);
            float radius = Radius(t) + pleat + rise;
            var point = Lerp(from, to, t) + Transform(new Vector3(radius * x, 0, radius * z * .9f), q);
            return Deform(point, StretchAt(point.Y));
        }

        int fabric = !hat && Shirt ? wool : dye.Fur;
        int border = hat || !Shirt ? dye.Stripe : outfit == Outfit.Tee ? Linen : rib;
        const int panels = 40;
        for (int i = 0; i < panels; i++)
        {
            float a = i * MathF.Tau / panels, b = (i + 1) * MathF.Tau / panels;
            var l = Surface(a, 0);
            var r = Surface(b, 0);
            if (!hat) PaperFacet(Deform(from, StretchAt(from.Y)), l, r, border);
            void Row(float t, int color)
            {
                var left = Surface(a, t);
                var right = Surface(b, t);
                PaperFacet(l, r, left, color);
                PaperFacet(left, r, right, color);
                l = left;
                r = right;
            }
            Row(.058f, border);
            Row(.095f, !hat && Shirt ? trim : WizardGold);
            Row(.52f, fabric);
            Row(1, fabric);
        }

        void Motif(float angle, float height, float size, float tilt, bool moon = false)
        {
            var (sin, cos) = SinCos(tilt);
            Vector3 Stitch(float x, float y) => Surface(
                angle + (cos * x - sin * y) * size / Radius(height),
                height + (sin * x + cos * y) * size / span, .72f);
            if (moon)
            {
                var outer = Stitch(Cos(1), Sin(1));
                var inner = outer;
                for (int i = 1; i <= 14; i++)
                {
                    float a = 1 + (MathF.Tau - 2) * i / 14;
                    float b = PI * (.5f + i / 14f);
                    var edge = Stitch(Cos(a), Sin(a));
                    var cut = Stitch(Cos(1) + Sin(1) * Cos(b), Sin(1) * Sin(b));
                    PaperFacet(outer, inner, edge, WizardGold);
                    PaperFacet(inner, edge, cut, WizardGold);
                    outer = edge;
                    inner = cut;
                }
                return;
            }
            var center = Stitch(0, 0);
            var last = Stitch(0, 1);
            for (int i = 1; i <= 10; i++)
            {
                float a = i * PI / 5, r = i % 2 == 0 ? 1 : .45f;
                var point = Stitch(r * Sin(a), r * Cos(a));
                PaperFacet(center, last, point, WizardGold);
                last = point;
            }
        }

        if (hat)
        {
            Motif(-.4f, .42f, 5.7f, .23f);
            Motif(.85f, .54f, 5, .46f, true);
            Motif(-1.92f, .51f, 5.2f, .72f, true);
            Motif(2.63f, .38f, 5.5f, -.37f);
        }
        else
        {
            Motif(-.52f, .44f, 6.7f, 1.14f, true);
            Motif(.55f, .42f, 6.5f, -.22f);
            Motif(.02f, .25f, 4.9f, .25f);
            for (int s = -1; s <= 1; s += 2)
            {
                Motif(1.28f * s, .29f, 6, s * .21f);
                Motif(2.12f * s, .59f, 7.1f, 1.16f, s > 0);
                Motif(2.59f * s, .27f, 5.6f, s * .25f);
            }
            Motif(PI, .55f, 7.2f, .36f);
        }
    }

    void WizardFace(Skeleton rig, Pose pose)
    {
        const int snow = 0xfffbef, pearl = 0xe5e7f2, silver = 0xc4cbe1;
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        Vector3 skull = new(18.5f, 18, 17);
        Oval(rig.Head, skull, q, WizardSkin, Mark.PlainHead);
        Oval(At(0, -1, -6), new(20, 20, 15), q, silver);
        float time = pose.ReducedMotion ? 0 : pose.Time;
        float sway = pose.ReducedMotion ? 0 : (1 - rig.Doze) * (1.4f * Sin(time * 1.87f) - 3 * pose.Turn);
        float open = rig.Mouth;
        var point = At(sway, -30 - 2 * open, 17);
        Oval(At(0, -11, 6), new(17.4f, 10.5f, 14), q, pearl);
        Stroke(At(0, -16, 13), point, 10.7f, 1.6f, pearl);
        Stroke(At(-2, -17, 17), point, 6.4f, 1.1f, pearl);
        for (int i = -2; i <= 2; i++)
        {
            var (x, z) = SinCos(i * .53f);
            Stroke(At(16 * x, 4, -16 * z - 1), At(19 * x, -14 + Abs(i), -17 * z),
                5, 3.5f, i % 2 == 0 ? silver : 0xd2d9e9);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            var ear = At(19 * s, -1, 1);
            Oval(ear, new Vector3(4.8f, 6.8f, 4.6f) * earScale, q, WizardSkin);
            Oval(At((19 + 1.7f * earScale) * s, -1, 3.8f),
                new Vector3(2.9f, 4, 2.2f) * earScale, q, earInk >= 0 ? earInk : 0xd17d78);
            Stroke(At(s * 15, 10, 3), At(s * 17, 0, 8), 5, 3, pearl);
            Stroke(At(s * 16, -5, 8), At(s * 11, -20, 11), 5.4f, 3.4f, silver);
            Stroke(At(s * 10, -14, 13), At(s * 5 + sway, -28, 14), 6.5f, 1.2f, pearl);
            if (rig.Lid > .81f && !anime)
            {
                float arc = pose.Action is Act.Purr or Act.Pat ? 1.5f : -1.2f;
                var lid = At(7.4f * s, arc, 16);
                Stroke(At(3.5f * s, .5f, 17), lid, .7f, 1, Nose);
                Stroke(lid, At(11.8f * s, .5f, 13.3f), 1, .7f, Nose);
            }
            else Eye(rig, pose, skull, s);
            float brow = (anime ? 10 : 8) + 1.6f * open - rig.Lid;
            var arch = At(8 * s, brow + .7f, 13);
            Stroke(At(3.5f * s, brow, 15), arch, 2.15f, 2.6f, snow);
            Stroke(arch, At(14 * s, brow - 1.8f, 10), 2.6f, 1, snow);
            Oval(At(12 * s, -5, 12), new(4, 2.6f, 1.85f), q * Tilt(-s * .27f),
                Blend(0xffa287, 0xf27678, rig.Blush));
        }

        // The moustache parts above the mouth and rides the cheeks on
        // each syllable. The tapered locks stay beneath the upper lip.
        if (open > .12f)
        {
            Oval(At(0, -11.6f - open, 22.3f), new(4.6f, 1 + open * 3.4f, 1.6f), q, 0x70263b);
            Oval(At(0, -12.1f - 3 * open, 23.6f), new(2.8f, 1.5f * open, .7f), q, 0xff8795);
        }
        else
        {
            var smile = At(0, -12.6f, 23);
            Stroke(At(-4, -11.2f, 22.4f), smile, .7f, .9f, Nose);
            Stroke(smile, At(4, -11.2f, 22.4f), .9f, .7f, Nose);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            var curl = At(s * 11, -10 + open, 18);
            Stroke(At(4.2f * s, -7.7f + open, 20), curl, 4, 3.25f, snow);
            Stroke(curl, At(s * 16.7f, -8 + open, 15), 3.25f, .72f, snow);
        }
        Oval(At(0, -3.7f, 18.4f), new(5.85f, 5.15f, 6.6f), q, 0xff9f86);
        Oval(At(-1.6f, -2, 24.1f), new(1.75f, .87f, .55f), q, 0xffdac0);

        var brim = At(0, 15.6f, -1);
        var peak = At(1 + sway, 42, -3);
        Oval(brim, new(23, 3.7f, 20), q, dye.Stripe);
        Oval(At(0, 16.8f, -1), new(23.6f, 3, 20.4f), q, dye.Fur);
        WizardCloth(brim, peak, q, true);
        Stroke(peak, At(7 + sway, 44, -3), 5, 3.9f, dye.Fur);
        Stroke(At(7 + sway, 44, -3), At(16 + sway, 40 + rig.Ear * 4, -3), 3.9f, .85f, dye.Fur);
    }
}
