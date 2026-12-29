using Moss.Core;
using System.Numerics;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    enum Hound { Pip, Spitz, Collie, Terrier, Pug, Dachshund, Retriever, Wolf, Rocky }
    Hound hound;

    void PrepareDog() => hound = pet == Species.Fox ? Hound.Wolf : breed switch
    {
        "spitz" => Hound.Spitz,
        "collie" => Hound.Collie,
        "terrier" => Hound.Terrier,
        "pug" => Hound.Pug,
        "dachshund" => Hound.Dachshund,
        "retriever" => Hound.Retriever,
        "rocky" => Hound.Rocky,
        _ => Hound.Pip
    };

    Palette DogPalette() => hound switch
    {
        Hound.Spitz => anime ? new(0xfffdf9, 0xdad6ef, 0xfff5ef, 0x54c7f7) : new(0xfffaf2, 0xddd8dc, 0xfff4e8, 0x699fc6),
        Hound.Collie => anime ? new(0x464565, 0x242039, 0xfff9ed, 0x65d5fa) : new(0x404356, 0x242535, 0xfff9ed, 0xd09247),
        Hound.Terrier => anime ? new(0xfffdf4, 0xd66a32, 0xfff2dc, 0xf69e44) : new(0xfffcf1, 0xaa532a, 0xfff2dc, 0xbc672a),
        Hound.Pug => anime ? new(0xffd59b, 0x694252, 0xffe1ae, 0xefa946) : new(0xe7bc85, 0x594046, 0xffd8ab, 0xc38850),
        Hound.Dachshund => anime ? new(0x75403c, 0x412237, 0xffac62, 0xffbe51) : new(0x603930, 0x38212b, 0xee995b, 0xdaa34d),
        Hound.Retriever => anime ? new(0xffcb5e, 0xdb712e, 0xffe59e, 0x8c7439) : new(0xefb448, 0xbf6726, 0xffe197, 0x8e582e),
        Hound.Rocky => anime ? new(0xffef85, 0xc27531, 0xfff59f, 0x774133) : new(0xffeb91, 0xb3783a, 0xfff2ae, 0x382538),
        Hound.Wolf => anime ? new(0x8e9fc4, 0x353b60, 0xfff8f2, 0xf8d65f) : new(0x78859e, 0x38435d, 0xf5f4ea, 0xddb354),
        _ => anime ? new(0xf7b263, 0x9a503e, 0xfff2d9, 0xf7973b) : new(0xdf9b58, 0x82432f, 0xfff2d9, 0xb66934)
    };

    void DogFace(Skeleton rig, Pose pose)
    {
        Vector3 skull = hound switch
        {
            Hound.Pug => new(34, 26, 24),
            Hound.Dachshund => new(27, 23, 25),
            Hound.Spitz => new(32, 28, 26),
            Hound.Terrier => new(28, 25, 24),
            Hound.Retriever => new(32, 27, 27),
            Hound.Rocky => new(26, 27, 24),
            Hound.Wolf => new(30, 25, 26),
            _ => new(30, 26, 26)
        };
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        if (hound == Hound.Rocky && outfit == Outfit.None) RockyCollar(rig);
        Oval(rig.Head, skull, q, dye.Fur, Mark.Head);
        for (int s = -1; s <= 1; s += 2)
        {
            if (hound is Hound.Wolf or Hound.Collie or Hound.Spitz)
            {
                DogPrickEar(rig, skull, s);
                // A swept ruff with a higher point at the cheekbone.
                int ruff = hound == Hound.Spitz ? dye.Fur : dye.Cream;
                Stroke(At(19 * s, -8, 4), At((skull.X + 5) * s, -3, -3), 9, 1.4f, ruff);
                Stroke(At(17 * s, -12, 3), At((skull.X + 3) * s, -13, -5), 9, 1.4f, ruff);
                Stroke(At(16 * s, -14, 0), At((skull.X - 2) * s, -21, -6), 7, 1.2f, ruff);
            }
            else if (hound == Hound.Rocky) RockyEar(rig, pose, s);
            else DogDropEar(rig, pose, skull, s);

            if (hound is Hound.Dachshund or Hound.Pip or Hound.Retriever)
            {
                float y = (anime ? 13.5f : 10.7f) * eyeScale + 1.5f * (rig.Mouth + s * pose.Gaze - rig.Lid);
                float z = skull.Z * Sqrt(Max(.01f, .84f - y * y / (skull.Y * skull.Y)));
                var arch = q * Quaternion.CreateFromYawPitchRoll(.43f * s, -y / skull.Y, -.22f * s);
                Oval(At(s * skull.X * .4f, y, z - .3f), new(4.4f, 2.1f, 1.4f), arch, dye.Cream);
            }
            Eye(rig, pose, skull, s);
        }
        DogJaw(rig, pose, skull.Z);
    }

    void RockyCollar(Skeleton rig)
    {
        // Let the tag pull down the front edge without burying the
        // back of the strap in the shoulders.
        var q = rig.BodyRotation * Quaternion.CreateFromAxisAngle(UnitX, .2f);
        var center = Lerp(rig.Chest, rig.Head, .22f);
        Vector3 At(float x, float y, float z) => center + Transform(new Vector3(x, y, z), q);
        Oval(center, new(21, 5.2f, 21), q, 0xbd3626 | Solid);
        Oval(At(0, -2, 20), new(2.1f, 2.8f, 2), q, 0xffcb53 | Enamel);
        Oval(At(0, -7, 21), new(4.4f, 4.8f, 2), q, 0x2674be | Enamel);
        Oval(At(-1.2f, -5.5f, 22.8f), new(1.2f, .82f, .56f), q, 0xb9edff | Shine);
    }

    void RockyEar(Skeleton rig, Pose pose, int s)
    {
        var q = rig.HeadRotation;
        var root = rig.Head + Transform(new Vector3(14 * s, 19, 1), q);
        float stride = pose.ReducedMotion ? 0 : Math.Clamp(pose.Speed / 250, 0, 1);
        float lag = stride * Sin(pose.Phase - .65f + s * .38f);
        var turn = q * Quaternion.CreateFromYawPitchRoll(.14f * s, -.36f * stride,
            -s * (.09f + rig.Ear + .16f * lag + .27f * rig.Doze));
        Vector3 At(float x, float y, float z) => root + Transform(new Vector3(s * x, y, z) * earScale, turn);
        int shell = earInk >= 0 ? earInk : dye.Fur;
        // Hinge each flap at its crest. The longer ear hangs a little lower.
        var crest = At(1, s > 0 ? 15 : 18, 0);
        float tip = (s > 0 ? -7 : 0) + 3 * lag;
        var flap = At(15, tip, 8);
        Stroke(At(-3, 0, 0), crest, 8.3f * earScale, 5.2f * earScale, shell);
        Stroke(crest, flap, 5.4f * earScale, 3.9f * earScale, shell);
        Stroke(At(3, 4, 5), flap, 5.2f * earScale, 3.7f * earScale, shell);
        Stroke(At(5, 6, 9), At(13, tip + 1, 11),
            2.4f * earScale, .9f * earScale, Blend(shell, dye.Stripe, .54f));
    }

    void DogPrickEar(Skeleton rig, Vector3 skull, int s)
    {
        bool fold = hound == Hound.Collie;
        float height = hound == Hound.Wolf ? 25 : fold ? 20 : 16;
        int shell = earInk >= 0 ? earInk : hound == Hound.Spitz ? dye.Fur : dye.Stripe;
        var q = rig.HeadRotation;
        var pivot = rig.Head + Transform(new Vector3(s * skull.X * .54f, skull.Y * .69f, 0), q);
        var turn = q * Quaternion.CreateFromYawPitchRoll(.25f * s, rig.Ear * .38f, -s * (.25f + rig.Ear));
        Vector3 At(float x, float y, float z) => pivot + Transform(new Vector3(s * x, y, z) * earScale, turn);

        var tip = At(1, height, -2);
        Stroke(At(-3, 0, 0), tip, 9 * earScale, (fold ? 4 : 1.7f) * earScale, shell);
        Stroke(At(4, 0, 0), tip, 8 * earScale, (fold ? 4 : 1.7f) * earScale, shell);
        int lining = hound == Hound.Wolf ? 0xe9a493 : 0xffabb1;
        Stroke(At(0, 3, 4), At(1, height - 4, 1), 6.1f * earScale, 1.3f * earScale, lining);
        if (fold)
            Stroke(tip, At(6, height - 10, 8), 4.1f * earScale, 2.5f * earScale, shell);
        Stroke(At(0, 2, 8), At(-4, 8, 9), 3.3f * earScale, .7f * earScale, dye.Fur);
    }

    void DogDropEar(Skeleton rig, Pose pose, Vector3 skull, int s)
    {
        bool pug = hound == Hound.Pug;
        bool fold = pug || hound == Hound.Terrier;
        bool longEar = hound == Hound.Dachshund;
        bool golden = hound == Hound.Retriever;
        int shell = earInk >= 0 ? earInk : dye.Stripe;
        var q = rig.HeadRotation;
        var pivot = rig.Head + Transform(new Vector3(s * skull.X * .72f, skull.Y * (fold ? .74f : .56f), fold ? 6 : 0), q);
        float stride = pose.ReducedMotion ? 0 : Math.Clamp(pose.Speed / 250, 0, 1);
        float swing = stride * Sin(pose.Phase - .45f + s * .27f);
        // When a cheek comes down, the corresponding long ear spreads out.
        float settle = fold ? 0 : Math.Clamp(((longEar ? 45 : 36) * earScale - pivot.Y) / 18, 0, 1);
        var turn = q * Quaternion.CreateFromYawPitchRoll(s * .36f, .15f + .24f * swing + .32f * stride + .4f * settle,
            s * ((fold ? .58f : .32f) + .19f * swing + rig.Ear + .64f * settle));
        Vector3 At(float x, float y, float z) => pivot + Transform(new Vector3(s * x, y, z) * earScale, turn);
        if (fold)
        {
            var crease = At(5, -1, 0);
            Stroke(At(-5, 0, 0), crease, 7 * earScale, 6.4f * earScale, shell);
            Stroke(crease, At(1, pug ? -13 : -18, 8), 7.5f * earScale, 3 * earScale, shell);
            Stroke(At(-4, 0, 2), At(1, pug ? -13 : -18, 8), 6.6f * earScale, 3 * earScale, shell);
            return;
        }
        // Hang the broad, velvet end from the same moving hinge as the root.
        float length = longEar ? 43 : golden ? 32 : 34;
        float width = golden ? 12 : longEar ? 9 : 10;
        Oval(At(1, -length * .41f, 0), new Vector3(width, length * .59f, width + 2) * earScale, turn, shell, Mark.Fur);
        Oval(At(1, -length * .72f, 1), new Vector3(width + .4f, 12, width + 2) * earScale, turn, shell, Mark.Fur);
        if (golden)
            Stroke(At(0, -18, -6), At(4, -35, -8), 7 * earScale, 1.8f * earScale, shell);
    }

    void DogJaw(Skeleton rig, Pose pose, float skullDepth)
    {
        var q = rig.HeadRotation;
        bool rocky = hound == Hound.Rocky;
        var pivot = rocky ? rig.Head - Transform(UnitY * 3.6f, q) : rig.Head;
        Vector3 At(float x, float y, float z) => pivot + Transform(new Vector3(x, y, z), q);
        bool pug = hound == Hound.Pug;
        float depth = hound switch
        {
            Hound.Dachshund => 16,
            Hound.Wolf or Hound.Rocky => 14,
            Hound.Collie or Hound.Retriever => 12,
            Hound.Pug => 6,
            Hound.Spitz => 8,
            _ => 10
        };
        float width = pug ? 13 : hound is Hound.Dachshund or Hound.Rocky ? 10 : 11.7f;
        int muzzle = pug ? dye.Stripe : dye.Cream;
        int lip = pug || (muzzle & 0xff00) < 0x5900 ? 0xf3a580 : Nose;
        float root = rocky ? skullDepth + 2 : skullDepth - (pug ? 3 : 4);
        float tip = root + depth;
        float pant = pose.ReducedMotion ? 0 : Math.Clamp(pose.Speed / 280, 0, 1) * (.55f + .1f * Sin(12 * pose.Time));
        float open = Max(rig.Mouth, Max(pant, pug ? (.58f + .42f * pose.Speech) * (1 - rig.Lid) : 0));
        Oval(At(0, -9, root), new(width, 8.8f, depth), q, muzzle);
        // The jaw pivots down behind the mouth, leaving the nose on the bridge.
        if (open > .025f)
        {
            Oval(At(0, -13 - 4 * open, root), new(width * .73f, 4.3f, depth * .88f), q, muzzle);
            Oval(At(0, -10 - 2.7f * open, tip - 1.2f), new(4.6f, 4.2f * open, 1.6f), q, 0x572338);
            var tongue = q * Tilt(pose.ReducedMotion ? 0 : .12f * Sin(12 * pose.Time));
            Oval(At(0, -11 - 4.1f * open, tip - .16f), new(3.2f, 4.7f * open, 1.4f), tongue, 0xff7c8d);
        }
        // Follow the curved muzzle so the smile also meets the fur in profile.
        Vector3 Point(float x, float y) => At(x, y, root + depth *
            Sqrt(1 - x * x / (width * width) - (y + 9) * (y + 9) / 77.44f));
        var center = Point(0, -9.9f);
        Stroke(Point(0, -6.4f), center, .92f, .76f, lip);
        for (int s = -1; s <= 1; s += 2)
        {
            var corner = Point(s * 3.1f, -11.3f);
            Stroke(center, corner, .8f, .85f, lip);
            Stroke(corner, Point(s * 6, -9.8f), .85f, .65f, lip);
        }
        if (rocky)
        {
            Oval(At(0, -4.5f, tip - 1), new(7.3f, 4.6f, 4), q, 0x211b2b | Enamel);
            Oval(At(-2, -3.3f, tip + 2.7f), new(2, 1.08f, .72f), q, 0xfffcf4 | Shine);
            return;
        }
        int black = pug ? 0x221924 | Enamel : Nose;
        Oval(At(0, -5.2f, tip - .36f), new(pug ? 5.4f : 4.7f, 3, 2.6f), q, black);
        Stroke(At(0, -5.6f, tip), At(0, -7.6f, tip), 2.4f, 1.3f, black);
        Oval(At(-1.38f, -4.1f, tip + 1.86f), new(1.14f, .65f, .49f), q, 0xffebe2 | Shine);
    }

    int DogPattern(Vector3 n, int color, Mark mark)
    {
        float x = Abs(n.X), y = n.Y, z = n.Z;
        if (mark != Mark.Head)
        {
            float bib = -y - .48f;
            if (mark == Mark.Body)
            {
                bib = Max(bib, z - .61f - .24f * y);
                if (hound == Hound.Collie)
                    bib = Max(bib, z - .22f + .14f * y);
                else if (hound == Hound.Terrier)
                {
                    float rump = 1 - 5 * (z + .48f) * (z + .48f) - 1.6f * (n.X + .54f) * (n.X + .54f);
                    float patch = 1 - 10 * (z - .13f) * (z - .13f) - 3 * (n.X - .7f) * (n.X - .7f);
                    color = Blend(color, dye.Stripe, Min(Max(rump, patch), y + .12f) * 10);
                }
                else if (hound == Hound.Wolf)
                    color = Blend(color, dye.Stripe, (y - .48f - .23f * z) * 1.7f);
                else if (hound == Hound.Pip)
                    color = Blend(color, dye.Stripe, .55f - (z + .5f) * (z + .5f) - .7f * x * x);
            }
            return Blend(color, dye.Cream, bib * 17);
        }

        float white = -.34f - y + .11f * z;
        switch (hound)
        {
            case Hound.Pip:
                float blaze = .13f - x - .36f * Abs(y - .46f);
                white = Max(white, Min(blaze, z));
                break;
            case Hound.Collie:
                // The cap parts to one side, then widens into a white bib.
                float stripe = .15f + .1f * y * y - Abs(n.X + .12f * y - .04f);
                white = Max(white, Min(z + .25f, Max(stripe, .07f - y - .61f * x)));
                break;
            case Hound.Terrier:
                float a = n.X + .53f - .17f * y, b = y - .35f;
                float spot = 1 - 5.6f * a * a - 2.6f * b * b;
                float ear = 1 - 11 * (n.X - .66f) * (n.X - .66f) - 5 * (y - .7f) * (y - .7f);
                color = Blend(color, dye.Stripe, Min(z + .28f, Max(spot, ear)) * 9);
                break;
            case Hound.Pug:
                float mask = 1 - (x - .39f) * (x - .39f) * 7 - (y + .1f) * (y + .1f) * 5.2f;
                float crease = Min(Abs(y - .34f - .68f * x + x * x * .78f), Abs(y - .59f - .35f * x) + .09f * x);
                if (z > .43f)
                {
                    color = Blend(color, dye.Stripe, mask * .92f);
                    if (x < .49f) color = Blend(color, dye.Stripe, (.05f - crease) * 10);
                }
                break;
            case Hound.Dachshund:
                white = Min(white, z - .69f + .19f * y);
                break;
            case Hound.Wolf:
                float mantle = Min(y - .22f - 1.09f * x, z + .31f);
                color = Blend(color, dye.Stripe, mantle * 15);
                white = Max(white, Min(z, Min(.44f - y, 1.45f * x - .26f - y)));
                break;
        }
        color = Blend(color, dye.Cream, white * 22);
        if (anime) return AnimeMarkings(color, n);
        if (z < .25f) return color;
        float blush = 1 - (x - .6f) * (x - .6f) * 28 - (y + .26f) * (y + .26f) * 66;
        return Blend(color, 0xfa8975, blush * (.44f + .48f * affection));
    }

    void DogTail(Skeleton rig, Pose pose)
    {
        var spine = rig.Tail;
        var basePoint = spine[0];
        var side = Transform(UnitX, rig.BodyRotation);
        var up = Transform(UnitY, rig.BodyRotation);
        var back = Transform(-UnitZ, rig.BodyRotation);
        bool spitz = hound == Hound.Spitz;
        bool ring = spitz || hound == Hound.Pug;
        float scale = hound switch
        {
            Hound.Terrier => .63f,
            Hound.Dachshund or Hound.Rocky => .89f,
            Hound.Pug => .58f,
            Hound.Spitz => .84f,
            _ => 1
        };

        float Radius(float u) => hound switch
        {
            Hound.Wolf => 6 + 8 * Sin(PI * u) - 4 * u,
            Hound.Collie => 6 + 5.4f * Sin(PI * u) - 3 * u,
            Hound.Retriever => 6 + 3.4f * Sin(PI * u) - 4 * u,
            Hound.Dachshund => 4.2f - 2.8f * u,
            Hound.Rocky => 4.8f - 2.4f * u,
            Hound.Terrier => 5.8f - 2.8f * u,
            Hound.Pug => 5.8f - 2 * u,
            Hound.Spitz => 7 + 5 * Sin(PI * u) - 3 * u,
            _ => 7.4f - 3.5f * u
        };

        float uncoil = pose.Action switch
        {
            Act.Lie => Math.Clamp(pose.Progress * 9, 0, 1),
            Act.Roll or Act.Tumble => Math.Clamp(6 * Min(pose.Progress, 1 - pose.Progress), 0, 1),
            _ => pose.Travel is TravelMode.Climb or TravelMode.Scramble or TravelMode.Grip
                ? Math.Clamp(pose.Lift, 0, 1) : rig.Doze
        };
        float pace = pose.ReducedMotion ? 0 : Math.Clamp(pose.Speed / 390, 0, 1);
        var previous = basePoint;
        float radius = Radius(0);
        for (int i = 1; i < spine.Length; ++i)
        {
            float u = i / (spine.Length - 1f);
            float next = Radius(u);
            var delta = spine[i] - basePoint;
            var point = basePoint + delta * scale;
            if (ring)
            {
                // The traveling wag drives the coil too. The loop opens a
                // little at a gallop and relaxes into the rig's sleeping curl.
                float angle = u * ((spitz ? 4.55f : 5.45f) - .9f * pace);
                float loop = spitz ? 13 : 9;
                float rise = u * (2 - u);
                float sway = Dot(side, delta) * (spitz ? .56f : .32f);
                float rear = (spitz ? 12 : 17) * rise + loop * Sin(angle);
                float height = (spitz ? 13 : 10) * rise + loop * (1 - Cos(angle));
                var coil = basePoint + side * (sway + 6 * u) + up * height + back * rear;
                point = Lerp(coil, point, uncoil);
            }
            else if (hound == Hound.Terrier)
                point += up * (15 * u * (1 - uncoil));
            if (pose.Travel is not (TravelMode.Climb or TravelMode.Scramble or TravelMode.Grip))
                point.Y = Max(next - .25f, point.Y);
            int band = hound switch
            {
                Hound.Wolf => u > .76f ? dye.Stripe : dye.Fur,
                Hound.Dachshund => u > .84f ? dye.Stripe : dye.Fur,
                Hound.Spitz => u < .24f ? dye.Stripe : dye.Fur,
                Hound.Pug => u > .84f ? dye.Cream : dye.Fur,
                _ => u > .73f ? dye.Cream : dye.Fur
            };
            Stroke(previous, point, radius - .04f, next, band);
            if (hound == Hound.Retriever && i + 3 < spine.Length && i is 5 or 7 or 9 or 11)
            {
                var fringe = basePoint + (spine[i + 3] - basePoint) - up * (next + 2);
                fringe.Y = Max(2, fringe.Y);
                Stroke(point - up * (next * .5f), fringe, next * .65f, 1.4f, band);
            }
            previous = point;
            radius = next;
        }
    }
}
