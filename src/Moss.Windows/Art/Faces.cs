using Moss.Core;
using System.Numerics;
using static System.Numerics.Vector3;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    void Face(Skeleton rig, Pose pose)
    {
        var h = rig.Head;
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => h + Transform(new Vector3(x, y, z), q);
        int fur = dye.Fur, dark = dye.Stripe;
        Vector3 radii = pet switch
        {
            Species.Mouse => new(23, 20, 21),
            Species.Hedgehog => new(22, 19, 20),
            Species.Finch => new(24, 22, 22),
            Species.Fox => new(30, 24, 25),
            _ => new(30, 26, 26)
        };
        Oval(h, radii, q, fur, Mark.Head);
        if (pet == Species.Finch)
        {
            // A soft backward sweep rather than a rigid vertical crest.
            for (int i = -1; i <= 1; i++)
            {
                float height = 18 + earScale * (8 + 4 * rig.Ear - 2 * Abs(i));
                var tuft = At(4 * i - 2, height, -5);
                Stroke(At(4 * i, 17, 2), tuft, 5.6f, 2.7f, earInk >= 0 ? earInk : fur);
                Stroke(tuft, At(5 * i - 5, height + 1, -11), 2.7f, .9f, earInk >= 0 ? earInk : fur);
            }
        }
        if (pet is Species.Duck or Species.Bird)
        {
            float crown = radii.Y;
            for (int i = 0; i < 3; i++)
            {
                var tip = At(5 * i - 6, crown + (7 - i * 2 + rig.Ear * 5) * earScale, -10 - i * 3);
                Stroke(At(i * 3 - 2, crown - 6, -3), tip, 5, 1.5f, earInk >= 0 ? earInk : i == 0 ? dark : fur);
            }
        }
        if (pet == Species.Hedgehog) Quills(h, radii, q, true);
        if (pet == Species.Aviator) Goggles(rig);

        for (int s = -1; s <= 1; s += 2)
        {
            float twitch = s * rig.Ear;
            switch (pet)
            {
                case Species.Fox:
                    float height = 16 + 26 * earScale;
                    var tip = At(s * 22 + 5 * twitch, height - Abs(twitch) * 5, -1);
                    Stroke(At(16 * s, 16, 1), tip, 11.9f, 3.4f, earInk >= 0 ? earInk : dark);
                    Stroke(At(s * 17, 20, 6), At(s * 21 + 4 * twitch, height - 5, 2),
                        7, 1.3f, dye.Cream);
                    for (int j = 0; j < 2; j++)
                        Stroke(At(s * 19, -6 - 4 * j, 9), At(s * (radii.X + 4 - j * 2), -3 - j * 8, 4),
                            7, 1, dye.Cream);
                    break;
                case Species.Mouse:
                    var shell = q * Quaternion.CreateFromYawPitchRoll(s * .44f, -.14f, -s * .45f + twitch);
                    var center = At(17 * s, 15, -3);
                    Oval(center, new Vector3(12.5f, 14, 6) * earScale, shell, fur, Mark.Ear);
                    Oval(center + Transform(UnitZ * 2.4f, shell), new Vector3(9.4f, 11, 4.7f) * earScale, shell, earInk >= 0 ? earInk : 0xe3847c);
                    Oval(center + Transform(new Vector3(-1.5f * s, 0, 3.9f), shell), new Vector3(7, 9, 3.6f) * earScale, shell, earInk >= 0 ? Blend(earInk, 0xffefce, .26f) : 0xffb39b);
                    break;
                case Species.Hedgehog:
                    Oval(At(s * 16, 12, 10), new Vector3(6, 6.5f, 4) * earScale, q, dark);
                    Oval(At(s * 16, 12, 12), new Vector3(4.2f, 4.6f, 3.2f) * earScale, q, earInk >= 0 ? earInk : 0xc57862);
                    break;
                case Species.Rabbit:
                    RabbitEar(rig, pose, s);
                    break;
                case Species.Bear or Species.Panda:
                    Oval(At(s * 21, 19, -2), new Vector3(11, 11, 8) * earScale, q, pet == Species.Panda ? dark : fur, Mark.Fur);
                    Oval(At(s * 21, 19, 2), new Vector3(7, 7, 5) * earScale, q, earInk >= 0 ? earInk : pet == Species.Panda ? 0x614553 : 0xd88966);
                    break;
            }
            Eye(rig, pose, radii, s);
        }
        if (Wings) Beak(rig, radii.Z);
        else Muzzle(rig, radii);
    }

    void RabbitEar(Skeleton rig, Pose pose, int side)
    {
        var (back, bend) = Skeleton.RabbitEars(pose, side);
        var hinge = rig.Head + Transform(new Vector3(11 * side, 13, -3), rig.HeadRotation);
        var root = rig.HeadRotation * Tilt(side * (-.15f + .62f * rig.Ear))
            * Quaternion.CreateFromAxisAngle(UnitX, -back);
        var joint = hinge + Transform(UnitY * (22 * earScale), root);
        var tip = root * Quaternion.CreateFromAxisAngle(UnitX, -bend);
        int lining = earInk >= 0 ? earInk : Rose;
        // Both layers wrap around the same joint, keeping the pink inset
        // attached when the soft end folds backwards.
        Oval(hinge + Transform(UnitY * (14 * earScale), root), new Vector3(8.5f, 17, 6.5f) * earScale, root, dye.Fur, Mark.Fur);
        Oval(joint + Transform(UnitY * (7 * earScale), tip), new Vector3(8.2f, 15, 6.2f) * earScale, tip, dye.Fur, Mark.Fur);
        Oval(hinge + Transform(new Vector3(0, 16, 3.25f) * earScale, root), new Vector3(5.3f, 13, 4.6f) * earScale, root, lining);
        Oval(joint + Transform(new Vector3(0, 5, 3.25f) * earScale, tip), new Vector3(5, 13, 4.3f) * earScale, tip, lining);
    }

    void Eye(Skeleton rig, Pose pose, Vector3 radii, int side)
    {
        if (anime)
        {
            AnimeEye(rig, pose, rig.Head, radii, side);
            return;
        }
        bool gold = pet == Species.BlackCat && breed == null;
        bool canary = pet == Species.Finch;
        bool rocky = family == Family.Dog && hound == Hound.Rocky;
        float x = radii.X * (gold ? .425f : canary ? .44f : .4f);
        float y = rocky ? 4.1f : Feline || pet == Species.Aviator ? -1 : .5f;
        float z = radii.Z * Sqrt(1 - x * x / (radii.X * radii.X) - y * y / (radii.Y * radii.Y));
        var q = rig.HeadRotation;
        var rot = q * Quaternion.CreateFromAxisAngle(UnitY, side * .39f);
        var origin = rig.Head + Transform(new Vector3(side * x, y, z), q);
        Vector3 At(float a, float b, float c) => origin + Transform(new Vector3(a, b, c), rot);

        float ex = eyeScale * (gold ? 7.4f : canary ? 5.1f : radii.X * .196f);
        float ey = (1 - rig.Lid) * (gold ? 7.9f * eyeScale : ex * 1.13f);
        if (rocky && ey >= 1.05f) ex *= .57f;
        if (ey < 1.05f)
        {
            bool smile = pose.Action is Act.Purr or Act.Pat or Act.Groom or Act.Dance || pose.Listening && pose.Beat > .5f;
            float curve = smile ? 1.8f : -1.55f;
            int lid = pet is Species.Penguin or Species.Hedgehog ? dye.Cream : dye.Fur;
            int line = canary ? 0x08080b : gold || pet == Species.Panda || ((lid >> 8) & 255) < 90 ? 0xffcd74 : Nose;
            for (int j = -2; j < 2; j++)
            {
                Vector3 Point(float t) => At(ex * t, curve * (1 - t * t), .55f - .72f * t * t);
                Stroke(Point(j / 2f), Point((j + 1) / 2f), 1, 1, line);
            }
            return;
        }

        // Shallow lenses tangent to the skull, with the pupil below the glints.
        int pupil = canary ? 0x070709 : 0x19141e;
        Oval(origin, new(ex + .8f, ey + .75f, 1.65f), rot, pupil | Enamel);
        if (pose.Action == Act.Dizzy && pose.Progress is > .045f and < .77f && ey > 2)
        {
            // Draw a curl on the curved lens. Let the recovering blink
            // hide the transition back to normal pupils and highlights.
            var previous = At(0, 0, 1.8f);
            float phase = pose.ReducedMotion ? 0 : -MathF.Tau * pose.Progress;
            for (int j = 1; j <= 20; j++)
            {
                float radius = .042f * j;
                float angle = .42f * j + phase;
                var next = At(radius * ex * Cos(angle), radius * ey * Sin(angle), 1.8f - radius * radius);
                Stroke(previous, next, 1, 1, (gold ? dye.Iris : 0xffefd4) | Shine);
                previous = next;
            }
            return;
        }
        Oval(At(0, -.19f, .48f), new(ex, ey, 1.8f), rot, dye.Iris | Enamel);
        var focus = rig.Focus;
        float gaze = Math.Clamp(pose.Gaze + focus.X * .8f, -1, 1) * ex * .24f;
        float look = -.16f * ey * focus.Y;
        float round = gold ? .58f + .14f * rig.Mouth : .77f;
        Oval(At(gaze, .06f * ey + look, 1.35f), new(ex * round, ey * .83f, 1.7f), rot, pupil | Enamel);
        float r = Min(ex * .32f, ey * .35f);
        Oval(At(gaze - ex * .25f, ey * .39f + look, 2.87f), new(r), rot, 0xfffcf4 | Shine);
        Oval(At(gaze + ex * .27f, -ey * .32f + look, 2.91f), new(r * .42f), rot, 0xffead8 | Shine);
    }

    void Muzzle(Skeleton rig, Vector3 radii)
    {
        var q = rig.HeadRotation;
        Vector3 At(float x, float y, float z) => rig.Head + Transform(new Vector3(x, y, z), q);
        bool snout = pet is Species.Bear or Species.Fox or Species.Panda;
        bool small = pet is Species.Mouse or Species.Hedgehog;
        float z = radii.Z;
        if (small)
        {
            Oval(At(0, -7, z - .4f), new(8.4f, 6.6f, 7.8f), q, dye.Cream);
            Stroke(At(0, -5, z - 6), At(0, -5, z + 4), 8, 4.5f, dye.Cream);
            z += 8;
        }
        if (snout)
        {
            float length = pet == Species.Fox ? 13 : 9;
            Oval(At(0, -8, z - 4), new(12, 9, length), q, dye.Cream);
            z += length - 4;
        }

        int lip = ((dye.Cream >> 8) & 255) < 100 ? 0xf5bead : Nose;
        int nose = pet switch
        {
            Species.Mouse => 0xff9893,
            Species.Rabbit => 0xb45a51,
            _ => Nose
        };
        float size = snout ? 4.3f : pet == Species.Hedgehog ? 3.7f : 3;
        Oval(At(0, -5, z), new(size, size * .7f, small ? 2.8f : 2), q, nose);
        if (pet == Species.Rabbit)
            Stroke(At(0, -5, z), At(0, -7, z + .2f), 1.9f, .65f, nose);
        Oval(At(-1, -4, z + (small ? 2.4f : 1.6f)), new(.72f), q, 0xffebe2 | Shine);
        Stroke(At(0, -6, z), At(0, -8, z - .5f), .86f, .7f, lip);

        if (small) z -= .8f;
        float mouth = rig.Mouth;
        if (mouth > .15f)
        {
            float open = Max(.47f, mouth);
            Oval(At(0, -10, z - 1), new(4 + open, 5 * open, 1.5f), q, 0x6e293e);
            Oval(At(0, -10 - 2 * open, z + .2f), new(3, 2 * open, 1), q, 0xff8490);
        }
        else
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Stroke(At(0, -8, z - .5f), At(2.4f * s, -9.4f, z - 1), .85f, .85f, lip);
                Stroke(At(2.4f * s, -9.4f, z - 1), At(4.7f * s, -8.5f, z - 1.3f), .85f, .68f, lip);
            }
        }

        if (pet != Species.Mouse) return;
        int whisker = ((dye.Fur >> 8) & 255) < 90 ? 0xf7dac4 : 0x784439;
        for (int s = -1; s <= 1; s += 2)
        {
            for (int j = 0; j < 2; j++)
            {
                var basePoint = At(s * radii.X * .49f, -8 - j * 2.5f, radii.Z * .82f);
                var mid = At(s * radii.X * .87f, -6.8f - j * 5.4f, radii.Z * .75f);
                var end = At(s * (radii.X + 7 - j), -7 - j * 9, radii.Z * .56f);
                Stroke(basePoint, mid, .87f, .74f, whisker);
                Stroke(mid, end, .74f, .38f, whisker);
            }
        }
    }

    // Staggered rings on the skull and back. Each bristle is rooted below
    // its local surface and swept towards the rump, even when the spine bends.
    void Quills(Vector3 center, Vector3 radii, Quaternion rotation, bool crown = false)
    {
        int rows = crown ? 5 : 8;
        for (int row = 0; row < rows; row++)
        {
            float a = -1.28f + (crown ? 1.74f : 2.5f) * row / (rows - 1);
            int count = 6 + (int)(Cos(a) * 5);
            for (int j = 0; j < count; j++)
            {
                float b = ((j + (row % 2) * .42f) / (count - .58f) - .5f) * (crown ? 2.78f : 3.4f);
                var normal = new Vector3(Cos(a) * Sin(b), Cos(a) * Cos(b), Sin(a));
                var basePoint = center + Transform(normal * (radii - new Vector3(1.8f)), rotation);
                var tip = basePoint + Transform(normal * (crown ? 6f : 8) - UnitZ * 6, rotation);
                int shade = Blend(dye.Stripe, dye.Fur, .15f + ((j * 3 + row) % 5) * .17f);
                Stroke(basePoint, tip, crown ? 5.4f : 6.5f, 1.25f, shade);
            }
        }
    }
}
