using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    Vector3 dotKey, dotFill, dotRim, dotNormal;
    Quaternion dotFace;
    float dotOpen, dotLook, dotRise, dotLid, dotMouth, dotRest;
    float dotGleamScale;
    int dotGleam;

    void RedDot(Skeleton rig, Pose pose)
    {
        var q = rig.HeadRotation;
        var radii = new Vector3(35, 32, 32) * rig.Squash;
        // With no feet below the shell, settle directly into the bedding.
        var center = rig.Head - UnitY * (8 * shelter * rig.Doze);
        Shadow(center - UnitY * radii.Y, radii.X, .48f);

        // Roll a little into each hop. The rig supplies the full rotation
        // during a tumble, as well as takeoff, compression and rebound.
        float roll = !pose.ReducedMotion && pose.Action is Act.Walk or Act.Run or Act.Bound
            ? .18f * Sin(pose.Phase) * Math.Clamp(pose.Speed / 160, 0, 1) : 0;
        dotFace = Tilt(roll) * Quaternion.CreateFromAxisAngle(UnitX, .16f);
        dotLook = Math.Clamp(pose.Gaze + rig.Focus.X, -1, 1) * 2.4f;
        dotRise = -1.8f * rig.Focus.Y;
        dotOpen = 1 - rig.Lid;
        dotLid = pose.Action is Act.Pat or Act.Purr or Act.Groom ? 3.4f : -2.8f;
        dotMouth = rig.Mouth;
        dotRest = rig.Doze;

        // Transform the studio lights into shell space so the reflections
        // stay in the room when the painted face turns away.
        var inverse = Quaternion.Conjugate(q);
        dotNormal = One / radii;
        dotKey = Transform(Normalize(-.71f * Right - .43f * Down + .56f * Toward), inverse);
        dotFill = Transform(Normalize(-.82f * Right - .22f * Down + .53f * Toward), inverse);
        dotRim = Transform(Normalize(.85f * Right + .44f * Down + .28f * Toward), inverse);
        // The illustrated Dot uses the ear controls for the tinted gleam.
        // Near each reflection, 1 - cos(angle) scales with radius squared.
        float beat = pose.ReducedMotion || !float.IsFinite(pose.Beat) ? 0 : Math.Clamp(pose.Beat, 0, 1);
        float size = earScale * (1 + .16f * beat);
        dotGleamScale = 1 / (size * size);
        dotGleam = earInk >= 0 ? earInk : dye.Cream;
        Oval(center, radii, q, dye.Fur, Mark.Head);
        // The lacquer shell is one surface. Its bottom crescent rolls on
        // the floor, below the face used by the lamp and the pat target.
        var shell = HeadBounds;
        HeadBounds = new(shell.X + .055f * shell.Width, shell.Y + .04f * shell.Height,
            .89f * shell.Width, .81f * shell.Height);
        if (outfit != Outfit.None) Neckwear(rig);
        for (int i = 0; i < 2; i++) DotHand(rig, pose, i);
    }

    int DotSurface(Vector3 n)
    {
        var normal = Normalize(n * dotNormal);
        float key = Dot(normal, dotKey);
        float fill = Dot(normal, dotFill);
        float rim = Dot(normal, dotRim);
        int red = Blend(dye.Fur, dye.Stripe, (.28f - key) * .67f);
        red = Blend(red, dye.Cream, (rim - .87f) * 3.1f);
        float distance = (1 - key) * dotGleamScale;
        red = Blend(red, dotGleam, .74f * Choreography.Ease(1 - distance * 11));
        float glint = Max((.012f - distance) * 134, (.004f - (1 - fill) * dotGleamScale) * 350);
        if (glint > 0) red = Blend(red, 0xfff9ed, glint) | Shine;

        var face = Transform(n, dotFace);
        if (face.Z < .15f) return red;
        float x = 35 * Abs(face.X), y = 32 * face.Y;
        if (y > 7 && x < 26)
        {
            int eye = DotEye(x, y, CopySign(1, face.X));
            if (eye != 0) return eye;
        }
        if (y > 10) return red;
        float width = 25 - 10 * dotRest, corner = 6 - 9 * dotRest;
        float height = 23.5f - 16 * dotRest - 4 * dotMouth;
        float d = x - width;
        const int ink = 0x180e1b | Enamel;
        // A short turned-up crease at either end of a tapering half ellipse.
        if (Abs(d) < 4.3f && Abs(y - corner + d * .48f + d * d * .085f) <
            (1.67f - .064f * d * d) * (1 - dotRest)) return ink;
        if (y > corner) return red;
        float v = (corner - y) / height;
        float radius = Sqrt(x * x + width * width * v * v);
        float slope = width * v / Max(1, radius);
        float lip = 1.3f + (1 - dotRest) * (1.6f + 6.6f * dotMouth) * slope * slope;
        if (Abs(radius - width) > lip) return red;
        if (dotMouth > .15f && y < -19.5f + 4 * dotMouth - .044f * x * x)
            return 0xff8295 | Enamel;
        return ink;
    }

    int DotEye(float x, float y, float side)
    {
        // The sloping lower lid clips the pupil as the upper lid closes.
        x = 12 + (x - 12) / eyeScale;
        y = 16 + (y - 16) / eyeScale;
        float u = (x - 4) / 17;
        if (u is < -.07f or > 1.07f) return 0;
        float closed = 14 + dotLid * 4 * u * (1 - u);
        float lower = closed + dotOpen * (15.6f - 1.55f * u - 2.25f * u * u - closed);
        float upper = closed + dotOpen * (26.8f - 7 * u - 8.75f * u * u - closed);
        float edge = Min(Min(y - lower, upper - y), x - 4 - .31f * (y - lower));
        if (edge < -1.1f) return 0;
        if (edge < .7f) return 0x1d1221 | Enamel;
        float dx = x - 9.5f - side * dotLook;
        float dy = (y - lower) / dotOpen - 2.4f - dotRise;
        if (dx * dx + .34f * dy * dy > 7.7f) return 0xfffdf6 | Shine;
        dx += side * 1.05f;
        dy -= 2.1f;
        if (dx * dx + dy * dy < 1.3f) return 0xffffff | Shine;
        return dye.Iris | Enamel;
    }

    void DotHand(Skeleton rig, Pose pose, int i)
    {
        bool lead = i == (pose.Direction < 0 ? 0 : 1);
        float p = pose.Progress;
        float reach = rig.HandReach(i);
        float grab = pose.AimX != 0 || pose.AimY != 0 ? reach :
            pose.Action == Act.Drag ? 1 : Choreography.Ease(p * 8) * Choreography.Ease((.95f - p) / .4f);
        float hold = pose.Action switch
        {
            Act.Wave when lead => Choreography.Ease((p - .07f) / .17f) * Choreography.Ease((.94f - p) / .16f),
            Act.Groom or Act.Kick or Act.Build when lead => Choreography.Ease(p * 6) * Choreography.Ease((1 - p) * 6),
            Act.Left when i == 0 => grab,
            Act.Right when i == 1 => grab,
            Act.Both or Act.Drag => grab,
            Act.Pounce => Choreography.Ease(p * 4) * Choreography.Ease((1 - p) * 4),
            _ => 0
        };
        if (mittens) hold = 1;
        if (hold < .025f) return;
        var tip = rig.Feet[i];
        float side = i == 0 ? -1 : 1;
        var root = rig.Head + Transform(new Vector3(22 * side, -6, 12) * rig.Squash, rig.BodyRotation);
        var elbow = Lerp(root, tip, .54f) + Transform(new Vector3(12 * side, -10, 1), rig.BodyRotation);
        elbow = Lerp(elbow, rig.Knees[i], reach);
        var previous = root;
        for (int j = 1; j <= 6; j++)
        {
            float t = j / 6f;
            var next = Lerp(Lerp(root, elbow, t), Lerp(elbow, tip, t), t);
            Stroke(previous, next, (6.5f - 3 * t) * hold, (6 - 3 * t) * hold, dye.Fur);
            previous = next;
        }
        Shadow(tip, 10, .15f * hold);
        if (mittens) Mitten(elbow, tip, 8 * hold);
        else
        {
            float radius = 7.1f * hold;
            Oval(tip, new(radius), rig.BodyRotation, dye.Fur);
            var glint = tip + radius * (.76f * Toward - .46f * Right - .41f * Down);
            Oval(glint, new(radius * .19f), rig.BodyRotation, 0xffece2 | Shine);
        }
    }
}
