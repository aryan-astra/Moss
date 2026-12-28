using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    enum CatKind
    {
        Tabby, Soot, Midnight, Tiger, Lion, Persian, Sphynx, Bengal,
        Ragdoll, Munchkin, British, Bobtail, Fold
    }

    CatKind catKind;
    const int CalicoInk = 0x383449;

    void PrepareCat() => catKind = breed switch
    {
        "tiger" => CatKind.Tiger,
        "lion" => CatKind.Lion,
        "persian" => CatKind.Persian,
        "sphynx" => CatKind.Sphynx,
        "bengal" => CatKind.Bengal,
        "ragdoll" => CatKind.Ragdoll,
        "munchkin" => CatKind.Munchkin,
        "shorthair" => CatKind.British,
        "bobtail" => CatKind.Bobtail,
        "fold" => CatKind.Fold,
        _ when pet == Species.BlackCat => guest ? CatKind.Midnight : CatKind.Soot,
        _ => CatKind.Tabby
    };

    Palette CatPalette() => catKind switch
    {
        CatKind.Soot => new(0x15151b, 0x101016, 0x26242e, 0xffc044),
        CatKind.Midnight => new(0x0c0c12, 0x09090f, 0x181820, 0xffcc44),
        CatKind.Tiger => new(0xff933d, 0x49252a, 0xfff6db, 0x54cbd2),
        CatKind.Lion => new(0xf6b44f, 0x923b2b, 0xfff0b7, 0xdd7a29),
        CatKind.Persian => new(0xfff8ec, 0xab93bf, 0xfffcf4, 0x43bcae),
        CatKind.Sphynx => new(0xf8b8b0, 0x9d617d, 0xffd6ba, 0xacd743),
        CatKind.Bengal => new(0xedac57, 0x633326, 0xffedb3, 0x92c64b),
        CatKind.Ragdoll => new(0xf6e3cc, 0x735366, 0xfffbf2, 0x51b3ff),
        CatKind.Munchkin => new(0x414361, 0x292743, 0xfffbeb, 0xa9ed73),
        CatKind.British => new(0x889ec5, 0x49547a, 0xbed0ed, 0xffac32),
        CatKind.Bobtail => new(0xfffbef, 0xdf713c, 0xffffff, 0x74cfaa),
        CatKind.Fold => new(0x9da5b4, 0x525b70, 0xe7e8ee, 0xd4f587),
        _ => new(0xfa973f, 0xb65523, 0xffce8f, anime ? 0xfff4dc : 0x4cc2a5)
    };

    bool ShortCoat => catKind is CatKind.Tabby or CatKind.Soot or CatKind.Midnight;

    void CatFace(Skeleton rig, Pose pose)
    {
        if (!anime)
        {
            SoftCatFace(rig, pose);
            return;
        }
        Vector3 radii = catKind switch
        {
            CatKind.Sphynx => new(26, 24, 23),
            CatKind.Midnight => new(27, 24, 24),
            CatKind.Bengal or CatKind.Soot => new(29, 25, 24),
            CatKind.British or CatKind.Fold => new(32, 27, 26),
            CatKind.Tiger => new(32, 26, 26),
            CatKind.Persian => new(31, 26, 24),
            _ => new(30, 25.5f, 25)
        };
        var q = rig.HeadRotation;
        if (catKind is CatKind.Lion or CatKind.Persian or CatKind.Ragdoll)
            CatRuff(rig, pose);
        Oval(rig.Head, radii, q, dye.Fur, Mark.Head);
        for (int side = -1; side <= 1; side += 2)
        {
            CatEar(rig, pose, radii, side);
            Eye(rig, pose, radii, side);
        }
        CatMuzzle(rig, radii);
    }

    void CatRuff(Skeleton rig, Pose pose)
    {
        bool lion = catKind == CatKind.Lion;
        var q = rig.HeadRotation;
        int fur = lion ? dye.Stripe : dye.Fur;
        float phase = pose.ReducedMotion ? 0 : .38f * Sin(2.3f * pose.Time)
            + .83f * Math.Clamp(pose.Speed / 210, 0, 1) * Sin(pose.Phase - .55f);
        var center = rig.Head + Transform(new Vector3(0, lion ? 0 : -3, -8), q);
        Oval(center, lion ? new(34, 31, 24) : new(30, 25, 20), q, fur, Mark.Fur);
        // Full overlapping locks follow the skull around the back. The
        // lower ones trail a running stride by a fraction of a beat.
        for (int i = 0; i < 12; i++)
        {
            float a = i * (MathF.Tau / 12);
            float x = Sin(a), y = Cos(a);
            float length = (lion ? 29 : 26) + .9f * Sin(5 * a) + phase * x;
            var lockCenter = center + Transform(new Vector3(x * length, y * (length - (lion ? 2 : 5)), 1 - 4 * y), q);
            var rot = q * Tilt(-a + .17f);
            int tint = lion ? Blend(fur, dye.Fur, .16f + .09f * y + .045f * (i & 1))
                : Blend(fur, dye.Cream, .35f - .25f * y);
            Oval(lockCenter, lion ? new(10.5f, 11.2f, 14) : new(9, 9.4f, 13), rot, tint, Mark.Fur);
        }
    }

    void CatEar(Skeleton rig, Pose pose, Vector3 r, int side)
    {
        var q = rig.HeadRotation;
        float rest = pose.Action is Act.Sleep or Act.Purr or Act.Pat ? rig.Lid : 0;
        float flick = pose.ReducedMotion ? 0 : rig.Ear * (1 + .22f * side)
            + .06f * Math.Clamp(pose.Speed / 180, 0, 1) * Sin(pose.Phase + .7f * side);
        int shell = earInk >= 0 ? earInk : catKind switch
        {
            CatKind.Bobtail => side < 0 ? CalicoInk : dye.Stripe,
            CatKind.Sphynx when side > 0 => dye.Stripe,
            CatKind.Tiger or CatKind.Ragdoll => dye.Stripe,
            _ => dye.Fur
        };
        float size = earScale;
        if (catKind is CatKind.Tiger or CatKind.Lion)
        {
            var center = rig.Head + Transform(new Vector3(side * 20, 21, 1), q);
            var round = q * Quaternion.CreateFromYawPitchRoll(side * .34f, -.2f, side * (.3f + flick));
            Oval(center, new Vector3(10, 10.4f, 7) * size, round, shell, Mark.Ear);
            Oval(center + Transform(UnitZ * (3 * size), round), new Vector3(7.5f, 7.4f, 5) * size, round, dye.Cream);
            Oval(center + Transform(new Vector3(0, -1, 5) * size, round), new Vector3(5.9f, 5.7f, 3.7f) * size,
                round, catKind == CatKind.Lion ? dye.Stripe : 0xe98b72);
            return;
        }
        if (catKind == CatKind.Fold)
        {
            var center = rig.Head + Transform(new Vector3(side * 20, 17, 7), q);
            var fold = q * Quaternion.CreateFromYawPitchRoll(side * .34f, -.35f, -side * (.36f + flick * .6f));
            var turn = center + Transform(new Vector3(0, 2, 6) * size, fold);
            var end = center + Transform(new Vector3(side * 3, -4, 11) * size, fold);
            Oval(center, new Vector3(11, 10, 9) * size, fold, Blend(shell, dye.Stripe, .35f), Mark.Ear);
            Stroke(turn, end, 9.4f * size, 4.8f * size, shell);
            return;
        }

        size *= catKind switch
        {
            CatKind.Persian or CatKind.British => .8f,
            CatKind.Sphynx => 1.42f,
            CatKind.Midnight => 1.15f,
            _ => 1
        };
        float width = Sqrt(size);
        float height = Min(30, 18.5f * size);
        var root = rig.Head + Transform(new Vector3(side * .54f * r.X, .59f * r.Y, -3), q);
        var ear = q * Quaternion.CreateFromYawPitchRoll(side * .28f, -.08f - .18f * rest,
            -side * (.24f + .27f * rest + .46f * flick));
        Vector3 At(float x, float y, float z) =>
            root + Transform(new Vector3(side * x * width, y * height, z * width), ear);
        // A rounded concha, a thick outer fold and a soft tip. The inner
        // surface is shallower than the rim and disappears on a rear view.
        int inner = Blend(0xff928b, shell, .19f);
        Oval(At(0, .14f, 0), new Vector3(11.5f * width, height * .59f, 8.1f * width), ear, shell, Mark.Ear);
        Stroke(At(-1, .19f, 0), At(1, 1, .4f), 9.5f * width, 3.5f * width, shell);
        Stroke(At(6, .13f, 1), At(1.3f, .99f, .35f), 5.5f * width, 3.3f * width, shell);
        Stroke(At(-.4f, .19f, 5.1f), At(.8f, .87f, 3.6f), 6.1f * width, 1.9f * width, inner);
        Stroke(At(0, .25f, 9), At(.4f, .62f, 6.9f), 2.65f * width, .84f * width, Blend(inner, Linen, .38f));
    }

    void CatMuzzle(Skeleton rig, Vector3 r)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        // Set the pads into the skull, leaving a short snout beyond the
        // eyes in profile. Keep the Persian's flatter face.
        float depth = r.Z - 3.6f;
        float padDepth = catKind == CatKind.Persian ? 4.5f : 6.4f;
        for (int side = -1; side <= 1; side += 2)
            Oval(At(side * 3.55f, -8.7f, depth), new(7.3f, 5.9f, padDepth), q, dye.Cream);
        Vector3 On(float x, float y, float offset = .4f)
        {
            float u = (Abs(x) - 3.55f) / 7.3f, v = (y + 8.7f) / 5.9f;
            float cheek = depth + padDepth * Sqrt(Max(0, 1 - u * u - v * v));
            float face = r.Z * Sqrt(Max(0, 1 - x * x / (r.X * r.X) - y * y / (r.Y * r.Y)));
            return At(x, y, Max(face, cheek) + offset);
        }
        int ink = (dye.Cream & 0xff00) < 0x6800 ? 0xffd9b6 : 0x472737;
        int nose = catKind is CatKind.Tiger or CatKind.Lion or CatKind.British ? Nose : 0xe86979 | Enamel;
        float open = Max(rig.Mouth, .5f * Max(rig.HandReach(0), rig.HandReach(1)));
        if (open > .12f)
        {
            // Seat the lip and tongue on the chin as it drops below the pads.
            Oval(At(0, -10 - 3.5f * open, depth + .8f), new(4.3f, 3.2f, padDepth * .5f), q, dye.Cream);
            var smile = On(0, -8.8f - 3 * open);
            var jaw = q * Quaternion.CreateFromAxisAngle(UnitX, .54f * open);
            Oval(smile, new(3.5f, 4.2f * open, 1.25f), jaw, 0x69253c);
            Oval(smile + Transform(new Vector3(0, -1.7f * open, 1), jaw), new(2.45f, 1.8f * open, .57f), jaw, 0xff8290);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            var dip = On(side * 2.2f, -9.3f);
            Stroke(On(0, -7.8f), dip, .83f, .79f, ink);
            Stroke(dip, On(side * 4.45f, -8.15f), .79f, .56f, ink);
        }
        Stroke(On(0, -5.6f), On(0, -7.9f), .94f, .74f, ink);
        var bridge = On(0, -5.15f, 1.05f);
        Oval(bridge, new(2.95f, 1.81f, 1.54f), q, nose);
        Stroke(On(0, -5.5f, .94f), On(0, -6.85f, .8f), 1.7f, .75f, nose);
        Oval(bridge + Transform(new Vector3(-.84f, .57f, 1.38f), q), new(.68f, .46f, .38f), q, 0xffe9dc | Shine);
    }

    int CatPattern(Vector3 n, int color, Mark mark)
    {
        float x = Abs(n.X), y = n.Y, z = n.Z;
        bool tiger = catKind == CatKind.Tiger;
        if (mark != Mark.Head)
        {
            if (catKind is CatKind.Tabby or CatKind.Tiger or CatKind.Fold)
            {
                // Arc down the flanks and taper each stripe at its end.
                if (mark == Mark.Body && y > -.22f && z > -.77f && z < .68f)
                {
                    float arc = z * (tiger ? 4.45f : 3.25f) + .24f * x * x + .12f * y;
                    float band = Abs(arc - Round(arc));
                    float width = (tiger ? .1f : .065f) + y * .18f;
                    color = Blend(color, dye.Stripe, (width - band) * 24);
                }
                else if (mark == Mark.Haunch && z < -.36f && y > 0)
                    color = Blend(color, dye.Stripe, (.13f * y - Abs(x + .29f * y - .69f)) * 35);
            }
            else if (catKind == CatKind.Bengal && y > -.36f)
            {
                // Offset rows of open rosettes, anchored to the local skin.
                float v = y * 2.8f + .43f * z;
                float u = (mark == Mark.Body ? z * 3.7f : n.X * 2.5f) + .47f * Round(v) - y * .82f;
                float a = u - Round(u), b = v - Round(v);
                float spot = .76f * a * a + b * b;
                if (spot < .084f)
                    color = Blend(color, dye.Stripe, spot < .023f - a * .07f ? .36f : .94f);
            }
            else if (catKind == CatKind.Bobtail)
            {
                if (n.X + .44f * z - .37f * y > .59f) color = dye.Stripe;
                else if (y - .56f * n.X - .74f * z > .97f) color = CalicoInk;
            }
            float bib = -.43f - y;
            if (mark == Mark.Body)
                bib = Max(bib, z - .7f - .23f * y - .39f * x * x);
            return Blend(color, dye.Cream, !anime ? ShortCoat ? 0 : 3 * bib : 14 * bib);
        }

        float white = -.51f - y + .14f * z;
        switch (catKind)
        {
            case CatKind.Tabby or CatKind.Tiger or CatKind.Bengal:
                // Three rounded, narrowing ticks over the eyes. The two
                // temple marks wrap from behind each cheek into profile.
                float side = Abs(x - .29f + .085f * z);
                float stripe = Min(x + .018f, side);
                float end = y - .31f - .35f * x;
                float rear = z + .74f - .32f * x;
                if (end > 0 && rear > 0)
                {
                    float width = Min(tiger ? .113f : .098f, .039f + .24f * end);
                    width = Min(width, .015f + .32f * rear);
                    color = Blend(color, dye.Stripe, (width - stripe) * 46 * Min(1, end * 15));
                }
                if (x > .45f && z > -.76f && z < .72f)
                {
                    float h = y - .21f * z + .22f - .11f * z * z;
                    float band = Min(Abs(h), Abs(h - .25f));
                    float width = (tiger ? .118f : .096f) - .12f * Max(0, z);
                    width = Min(width, .33f * Min(z + .76f, .72f - z));
                    color = Blend(color, dye.Stripe, (width - band) * 37);
                }
                if (tiger && z > .3f)
                {
                    float brow = x - .43f;
                    white = Max(white, .065f - 2.2f * brow * brow - Abs(y - .295f + .23f * brow));
                }
                break;
            case CatKind.Bobtail:
                float cap = x + .33f * y + .16f * z;
                if (y > -.2f - .14f * n.X && cap > .47f)
                    color = n.X < 0 ? CalicoInk : dye.Stripe;
                break;
            case CatKind.Ragdoll or CatKind.Munchkin:
                if (catKind == CatKind.Ragdoll)
                    color = Blend(color, dye.Stripe, 10 * (z - .29f + .39f * y));
                if (z > .1f) white = Max(white, .5f - y - 2.5f * x + 1.36f * x * x);
                break;
            case CatKind.Persian or CatKind.Fold:
                if (y > .64f - .19f * x)
                    color = Blend(color, dye.Stripe, catKind == CatKind.Fold ? .34f : .24f);
                if (catKind == CatKind.Fold && z > .24f && y > .4f && Abs(x - .28f + .16f * y) < .067f)
                    color = dye.Stripe;
                break;
            case CatKind.Sphynx:
                if (n.X + .47f * y > .83f && y > .21f) color = dye.Stripe;
                float crease = y + .32f * x * x;
                if (z > 0 && x < .4f && Min(Abs(crease - .43f), Abs(crease - .56f)) < .027f)
                    color = Blend(color, dye.Stripe, .42f - x);
                break;
            case CatKind.British:
                color = Blend(color, dye.Cream, .33f * Math.Clamp(5 * y - 2.67f, 0, 1));
                break;
        }
        if (z > .3f)
        {
            white = Max(white, -.09f - y - .96f * x);
            color = Blend(color, dye.Cream, anime ? white * 22 :
                ShortCoat ? 0 : 5 * white * Math.Clamp((z - .3f) * 6, 0, 1));
            float cx = x - .615f, cy = y + .268f;
            float warmth = 1 - 36 * cx * cx - 106 * cy * cy;
            color = Blend(color, 0xff8082, warmth * ((anime ? .65f : 0) + .6f * affection));
            // Two little tapered cheek dashes lie on the face itself.
            // They naturally disappear behind the contour in a turn.
            if (anime && catKind != CatKind.Sphynx && x is > .34f and < .77f)
            {
                float u = x - .34f;
                float line = Min(Abs(y + .34f - .065f * u), Abs(y + .398f + .14f * u));
                int ink = (color & 0xff00) < 0x6100 ? 0xffd8b6 : 0x713b35;
                color = Blend(color, ink, (.039f - .054f * u - line) * 23);
            }
        }
        return anime && catKind == CatKind.Soot ? AnimeMarkings(color, n) : color;
    }

    void CatTail(Skeleton rig, Pose pose)
    {
        var spine = rig.Tail;
        if (catKind == CatKind.Bobtail)
        {
            var q = rig.BodyRotation;
            var pom = spine[3];
            Stroke(spine[0], pom, 5, 7, dye.Fur);
            Oval(pom, new(10, 11, 10), q, CalicoInk, Mark.Fur);
            Oval(pom + Transform(new Vector3(4, 4, -4), q), new(6.4f), q, dye.Stripe, Mark.Fur);
            return;
        }
        bool plume = catKind is CatKind.Persian or CatKind.Ragdoll;
        float speed = pose.ReducedMotion ? 0 : Math.Clamp(pose.Speed / 420, 0, 1);
        float Radius(float t) => !anime && ShortCoat ? 4.55f - 2.22f * t : catKind switch
        {
            CatKind.Persian or CatKind.Ragdoll => 6.7f + (4.2f - speed) * Sin(PI * t) - 1.1f * t,
            CatKind.Lion => 4.3f - 1.7f * t,
            CatKind.Sphynx => 3.8f - 2.2f * t,
            CatKind.Midnight => 4.2f - 1.2f * t,
            CatKind.Bengal or CatKind.Soot => 5.4f - 1.5f * t,
            CatKind.British => 7.2f - 1.2f * t,
            _ => 6.4f - 1.3f * t
        };
        var last = spine[0];
        float start = Radius(0);
        for (int i = 1; i < spine.Length; i++)
        {
            float t = i / (spine.Length - 1f);
            var point = spine[i];
            if (i + 1 < spine.Length) point += (spine[i - 1] + spine[i + 1] - 2 * point) * .125f;
            int band = catKind switch
            {
                CatKind.Tabby when i is 4 or 5 or 9 or 10 => anime ? dye.Stripe : Blend(dye.Fur, dye.Stripe, .72f),
                CatKind.Tabby or CatKind.Munchkin when i >= 13 && (anime || catKind == CatKind.Munchkin) => dye.Cream,
                CatKind.Tiger or CatKind.Bengal when i is 3 or 6 or 7 or 10 or >= 13 => dye.Stripe,
                CatKind.Fold when i is 5 or 10 or 14 => Blend(dye.Fur, dye.Stripe, .69f),
                _ when plume => Blend(dye.Fur, dye.Stripe, catKind == CatKind.Ragdoll ? .6f + .4f * t : .42f),
                _ => dye.Fur
            };
            float radius = Radius(t);
            Stroke(last, point, start - .04f, radius, band);
            last = point;
            start = radius;
        }
        if (catKind == CatKind.Lion)
        {
            var basePoint = spine[^2];
            Stroke(basePoint, last, 4.6f, 6.7f, dye.Stripe);
            Stroke(last, last + (last - basePoint) * 1.48f, 6.6f, 1.9f, dye.Stripe);
        }
    }
}
