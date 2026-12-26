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
        bool small = pet is Species.Bean or Species.Octopus or Species.Axolotl;
        Oval(h, new(30, pet == Species.Octopus ? 29 : 26, 26), q, fur, Mark.Head);
        if (pet == Species.Bean)
        {
            for (int i = 0; i < 19; i++)
            {
                float a = i * Tau / 19;
                Oval(At(25 * Cos(a), 22 * Sin(a), 8), new(6 + i % 3), q, Blend(fur, dark, .09f * (i % 4)), Mark.Ear);
            }
            Stroke(At(0, 21, 0), At(0, 32, 0), 2, 1.4f, 0x51672f);
        }
        if (pet is Species.Duck or Species.Bird)
        {
            for (int i = 0; i < 3; i++)
            {
                var tip = At(6 * i - 3, 33 - i * 3, -10 - i * 3);
                Stroke(At(i * 3, 20, -3), tip, 6, 1.7f, i == 0 ? dark : fur);
            }
        }

        for (int s = -1; s <= 1; s += 2)
        {
            float twitch = s * rig.Ear;
            switch (pet)
            {
                case Species.Fox:
                case Species.Cat:
                    float height = pet == Species.Cat ? 40 : 44;
                    var tip = At(s * 22 + 5 * twitch, height - Abs(twitch) * 5, -1);
                    var basePoint = At(16 * s, 17, 1);
                    Stroke(basePoint, tip, 11.9f, 2.7f, fur);
                    Stroke(At(s * 17, 20, 6), At(s * 22 + 4 * twitch, height - 4, 2), 7, 1.3f, pet == Species.Fox ? dark : 0xf38376);
                    break;
                case Species.Rabbit:
                    var lean = q * Tilt(-s * .17f + twitch);
                    Oval(At(s * 14, 34, -3), new(8.7f, 23, 6.5f), lean, fur);
                    Oval(At(s * 14, 35, .25f), new(5.3f, 18.5f, 4.6f), lean, Rose);
                    break;
                case Species.Bear:
                case Species.Panda:
                    Oval(At(s * 21, 19, -2), new(11, 11, 8), q, pet == Species.Panda ? dark : fur);
                    Oval(At(s * 21, 19, 2), new(7, 7, 5), q, pet == Species.Panda ? 0x614553 : 0xd88966);
                    break;
                case Species.Bean:
                    var leaf = q * Tilt(-s * .91f + twitch);
                    Oval(At(s * 9, 37, 1), new(6, 13, 4), leaf, s == 1 ? 0xa6c83b : 0x7da334);
                    Stroke(At(0, 30, 3), At(s * 12, 40, 5), 1.3f, .6f, 0x587130);
                    break;
                case Species.Dog:
                    var flap = q * Tilt(s * (.25f + .1f * Sin(pose.Phase)) + twitch);
                    Oval(At(s * 27, 1, 0), new(10.5f, 22, 12), flap, dark);
                    Oval(At(s * 29, -9, 1), new(10, 13, 12), flap, dark);
                    break;
                case Species.Axolotl:
                    for (int j = -1; j <= 1; j++)
                    {
                        var end = At(s * (j == 0 ? 47 : 41), 3 + j * 19, -3);
                        var start = At(s * 21, 0, -4);
                        Stroke(start, end, 5, 3.4f, dark);
                        for (int k = 1; k <= 3; k++)
                        {
                            var branch = Lerp(start, end, .25f + .17f * k);
                            Stroke(branch, branch + Transform(new Vector3(s * 2, 7, 0), q), 2, 1.5f, 0xf87999);
                        }
                    }
                    break;
            }
            // Eyes are tangent to the head, with a lit iris, pupil and two glints.
            float eye = small ? 13.2f : 11.8f;
            float blink = Math.Clamp(rig.Lid, 0, 1);
            float ey = 5.9f * (1 - blink);
            float ex = small ? 3.9f : 5.3f;
            float ez = small ? 23.1f : 23.95f;
            float y = pet == Species.Cat ? -.6f : 0;
            var rot = q * Quaternion.CreateFromAxisAngle(UnitY, s * .34f);
            var origin = At(s * eye, y, ez);
            Vector3 Eye(float a, float b, float c) => origin + Transform(new Vector3(a, b, c), rot);
            if (ey < 1.1f)
            {
                float curve = pose.Action == Act.Purr ? 1.6f : -1.5f;
                int line = DarkFur() ? 0xfac15a : Nose;
                Stroke(Eye(-4.5f, 0, 1), Eye(0, curve, 1), .94f, 1.2f, line);
                Stroke(Eye(0, curve, 1), Eye(4.5f, 0, 1), 1.2f, .94f, line);
            }
            else
            {
                Oval(origin, new(ex + .75f, ey + .72f, 2.3f), rot, 0x281a27 | Enamel);
                Oval(Eye(0, -.15f, 1.3f), new(ex, ey, 1.8f), rot, dye.Iris | Enamel);
                float gaze = pose.Gaze * 1.45f;
                Oval(Eye(gaze, .08f * ey, 2.35f), new(ex * .76f, ey * .86f, 1.8f), rot, 0x231825 | Enamel);
                float r = Min(1.6f, ey * .31f);
                Oval(Eye(gaze - 1.35f, ey * .36f, 4), new(r), rot, 0xfffcf4 | Shine);
                Oval(Eye(gaze + 1.5f, -ey * .32f, 4), new(.67f), rot, 0xffead8 | Shine);
            }
        }

        float mouth = rig.Mouth;
        if (Wings)
        {
            bool duck = pet == Species.Duck;
            Oval(At(0, -9 - 3 * mouth, 26), new(duck ? 9 : 5, 2.8f, 7), q, 0xe96d27);
            Oval(At(0, -6, 27), new(duck ? 10.8f : 6.5f, 4, duck ? 9 : 7), q, Bill);
            return;
        }
        bool muzzle = pet is Species.Bear or Species.Dog or Species.Fox or Species.Panda;
        float snout = muzzle ? 30 : 26.4f;
        if (muzzle) Oval(At(0, -8, 22), new(12, 9, 9), q, dye.Cream);
        int lip = DarkFur() ? 0xf4b896 : Nose;
        if (!small)
        {
            int nose = pet is Species.Cat or Species.Rabbit ? 0xa8564a : Nose;
            Oval(At(0, -5, snout), new(muzzle ? 4.3f : 2.9f, muzzle ? 2.7f : 1.75f, 2), q, nose);
            Stroke(At(0, -6, snout), At(0, -8, snout), .86f, .7f, lip);
        }
        if (mouth > .15f || small && pet == Species.Bean)
        {
            float open = Max(.47f, mouth);
            Oval(At(0, -10, snout), new(4 + open, 5 * open, 1.5f), q, Nose);
            Oval(At(0, -10 - 2 * open, snout + 1.2f), new(3, 2 * open, 1), q, 0xff8490);
        }
        else
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Stroke(At(0, -8, snout), At(2.4f * s, -9.6f, snout), .8f, .8f, lip);
                Stroke(At(2.4f * s, -9.6f, snout), At(5 * s, -8.5f, snout - .35f), .8f, .68f, lip);
            }
        }
        if (pet == Species.Cat)
        {
            int whisker = DarkFur() ? 0xf9d4b8 : 0x784439;
            for (int s = -1; s <= 1; s += 2)
                for (int j = 0; j < 2; j++)
                    Stroke(At(s * 17, -9 - j * 3, 20), At(s * 35, -7 - j * 9, 18), .72f, .44f, whisker);
        }

        bool DarkFur() => ((fur >> 8) & 255) < 90;
    }
}
