using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    // The eye, cheek and expression all live on the same curved surface.
    // That keeps the far eye behind the nose, even halfway through a blink.
    float catLookX, catLookY, catOpen, catMouth, catSpin;
    bool catSmile, catDizzy;

    void SoftCatFace(Skeleton rig, Pose pose)
    {
        Vector3 radii = catKind switch
        {
            CatKind.Midnight => new(21.6f, 20.8f, 20.1f),
            CatKind.Sphynx => new(22, 20, 20.5f),
            CatKind.Fold or CatKind.British or CatKind.Persian => new(26.2f, 22.4f, 22),
            CatKind.Tiger or CatKind.Lion => new(27, 23, 22),
            _ => new(23.4f, 21, 21)
        };
        catLookX = Math.Clamp(pose.Gaze + rig.Focus.X * .56f, -1, 1) * .032f;
        catLookY = -.034f * rig.Focus.Y;
        catOpen = Math.Clamp(1 - rig.Lid, 0, 1);
        catSmile = pose.Action is Act.Pat or Act.Purr or Act.Dance or Act.Groom || pose.Listening && pose.Beat > .4f;
        catMouth = rig.Mouth;
        catDizzy = pose.Action == Act.Dizzy && pose.Progress is > .045f and < .77f;
        catSpin = pose.ReducedMotion ? 0 : MathF.Tau * pose.Progress;
        if (catKind == CatKind.Lion) CatRuff(rig, pose);
        Oval(rig.Head, radii, rig.HeadRotation, dye.Fur, Mark.Head);
        for (int side = -1; side <= 1; side += 2)
        {
            if (catKind is CatKind.Lion or CatKind.Tiger or CatKind.Fold)
                CatEar(rig, pose, radii, side);
            else PointedEar(rig, pose, radii, side);
        }
    }

    void PointedEar(Skeleton rig, Pose pose, Vector3 radii, int side)
    {
        float rest = pose.Action is Act.Sleep or Act.Pat or Act.Purr ? rig.Lid : 0;
        float flick = pose.ReducedMotion ? 0 : rig.Ear * (1 + .2f * side)
            + .08f * Math.Clamp(pose.Speed / 180, 0, 1) * Sin(pose.Phase + .67f * side);
        var q = rig.HeadRotation;
        float amount = earScale * (catKind switch
        {
            CatKind.Persian or CatKind.British => .78f,
            CatKind.Sphynx => 1.22f,
            CatKind.Midnight => 1.08f,
            _ => 1
        });
        int shell = earInk >= 0 ? earInk : catKind switch
        {
            CatKind.Bobtail => side < 0 ? CalicoInk : dye.Stripe,
            CatKind.Sphynx when side > 0 => dye.Stripe,
            CatKind.Ragdoll => dye.Stripe,
            _ => dye.Fur
        };
        float width = Sqrt(amount);
        float height = Min(30, 24.4f * amount);
        var root = rig.Head + Transform(new Vector3(side * .49f * radii.X, radii.Y * .45f, -1), q);
        var ear = q * Quaternion.CreateFromYawPitchRoll(side * .25f, -.05f - .19f * rest,
            -side * (.17f + .35f * rest + .54f * flick));
        Vector3 At(float x, float y, float z) =>
            root + Transform(new Vector3(side * x * width, y * height, z * width), ear);
        // One taper with a rounded tip, rooted well below the brow.
        Stroke(At(0, 0, 0), At(.9f, 1, 0), 11.8f * width, 2.55f * width, shell);
        int lining = Blend(shell, 0xffc4a0, catKind is CatKind.Soot or CatKind.Midnight ? .105f : .48f);
        Stroke(At(-.55f, .26f, 6.2f), At(.3f, .88f, 3.2f), 4.55f * width, .84f * width, lining);
    }

    int CatFeatures(Vector3 n, int baseColor)
    {
        if (n.Z < .35f) return baseColor;
        float x = Abs(n.X), y = n.Y + .108f;
        if (x < .15f && y < -.11f)
        {
            if (catMouth > .12f)
            {
                float height = .216f * catMouth;
                float h = (y + .22f + height * .78f) / height;
                if (x * x * 40 + h * h < 1) return h < -.28f ? 0xed8591 : 0x511f28;
            }
            if (!ShortCoat && Abs(y + .184f) < .054f && x < .073f + .63f * (y + .184f))
                return catKind is CatKind.Tiger or CatKind.Lion ? 0x361f1c : 0xe07e89;
        }
        // Distances on the tangent plane keep the colored iris circular.
        float u = (x - .425f) / (.207f * eyeScale);
        if (Abs(u) > 1.6f) return baseColor;
        float v = y / (.248f * eyeScale);
        if (Abs(v) > 1.6f) return baseColor;
        float crease = (catSmile ? .29f : -.24f) * (1 - u * u);
        v -= crease * (1 - catOpen);
        if (catOpen < .12f)
            return u * u + 50 * v * v <= 1 ? (pet == Species.BlackCat && breed == null ? dye.Iris : 0x381e15) | Shine : baseColor;
        v /= catOpen;
        float rr = u * u + v * v;
        if (rr > 1)
        {
            if (rr < 2.35f && pet == Species.BlackCat && breed == null)
                return Blend(baseColor, dye.Iris, .07f * (2.35f - rr));
            return baseColor;
        }
        if (catDizzy)
        {
            float r = Sqrt(rr);
            float spin = Cos(Atan2(v, u) + catSpin + 12 * r);
            return (spin > .18f || r < .12f ? dye.Iris : 0x140e0e) | Shine;
        }
        float pupilX = CopySign(1, n.X) * u - catLookX / (.207f * eyeScale);
        float pupilY = v - catLookY / (.248f * eyeScale);
        if (pupilX * pupilX + pupilY * pupilY > .56f) return dye.Iris | Shine;
        float glintX = pupilX + .24f, glintY = pupilY - .36f;
        if (glintX * glintX + glintY * glintY < .026f) return 0xfffffa | Shine;
        return (pet == Species.BlackCat ? 0x060508 : 0x20120b) | Shine;
    }
}
