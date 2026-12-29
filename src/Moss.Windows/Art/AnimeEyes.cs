using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    float gazeOffset;
    bool starry;

    void AnimeEye(Skeleton rig, Pose pose, Vector3 center, Vector3 radius, int side)
    {
        bool aviator = pet == Species.Aviator;
        bool soot = pet == Species.BlackCat && breed == null;
        bool moss = pet == Species.Bean;
        bool rocky = family == Family.Dog && hound == Hound.Rocky;
        float x = radius.X * (soot ? .451f : .43f);
        float y = radius.Y * (rocky ? .17f : aviator ? -.068f : moss ? .107f : Duck ? .06f : .032f);
        float z = radius.Z * Sqrt(1 - x * x / (radius.X * radius.X) - y * y / (radius.Y * radius.Y));
        var origin = center + Transform(new Vector3(x * side, y, z), rig.HeadRotation);
        var rot = rig.HeadRotation * Quaternion.CreateFromYawPitchRoll(side * .42f, -y / radius.Y,
            side * (pet == Species.Fox ? .15f : .035f));
        Vector3 At(float u, float v, float w) => origin + Transform(new Vector3(u, v, w), rot);

        float rx = eyeScale * radius.X * (rocky ? .19f : soot ? .315f : moss || pet == Species.Octopus ? .252f : .286f);
        float ry = eyeScale * radius.Y * (aviator ? .29f : pet == Species.Fox ? .322f : .376f);
        float open = Math.Clamp(1 - rig.Lid, 0, 1);
        float height = open * ry;
        int ink = (soot || pet == Species.Panda || (dye.Fur & 0xff00) < 0x4800 && pet != Species.Penguin)
            ? 0xffce8c : 0x321c34;
        if (height < 1.65f)
        {
            bool smile = pose.Action is Act.Pat or Act.Purr or Act.Dance or Act.Groom ||
                pose.Listening && pose.Beat > .5f;
            float arc = ry * (smile ? .35f : -.21f);
            Vector3 Lid(float t) => At(t * rx * .89f, arc * (1 - t * t), .64f - 1.0f * t * t);
            for (int i = -3; i < 3; ++i)
                Stroke(Lid(i / 3f), Lid((i + 1) / 3f), i == -3 ? .68f : 1.21f,
                    i == 2 ? .68f : 1.21f, ink | Shine);
            return;
        }

        // The glints, pupil and coloured crescent all live on the same
        // ellipsoid. Gaze changes the iris without detaching the eyelashes.
        gazeOffset = pose.Gaze * .19f;
        starry = pose.Action is Act.Dance or Act.Speak or Act.Wave ||
            pose.Listening && pose.Beat > .55f && !pose.ReducedMotion;
        bool dizzy = pose.Action == Act.Dizzy && pose.Progress is > .045f and < .77f && height > 2;
        Oval(origin, new(rx, height, 1.78f), rot, 0x321c34 | Shine, dizzy ? Mark.None : Mark.Iris);
        if (dizzy)
        {
            var last = At(0, 0, 1.88f);
            float offset = pose.ReducedMotion ? 0 : -MathF.Tau * pose.Progress;
            for (int j = 1; j <= 25; j++)
            {
                float r = .033f * j, angle = .42f * j + offset;
                var next = At(r * rx * Cos(angle), r * height * Sin(angle), 1.88f - r * r);
                Stroke(last, next, 1.06f, 1.06f, 0xfff5c9 | Shine);
                last = next;
            }
            return;
        }
        if (open < .5f || pet is Species.Dog or Species.Bear or Species.Penguin or Species.Bean
            or Species.Mouse or Species.Hedgehog or Species.Finch) return;
        // A tapered brush flick at the outer corner of the upper lash.
        var outer = At(side * rx * .73f, .54f * height, .48f);
        Stroke(outer, At(side * rx * 1.26f, .75f * height, -1.5f), 1.43f, .26f, 0x2a182d | Shine);
        if (pet is Species.Rabbit or Species.Aviator)
            Stroke(outer, At(side * rx * 1.04f, height, -1.5f), 1.13f, .2f, 0x2a182d | Shine);
    }

    int Iris(Vector3 n)
    {
        const int ink = 0x291932;
        float y = n.Y;
        if (n.Z < .39f + y * .145f || y > .76f) return ink;
        float x = n.X - gazeOffset;
        float r2 = x * x + (y - .04f) * (y - .04f);
        if (r2 > .756f) return y > .06f ? 0xffe3ec : 0xfffaf5;
        int jewel = pet == Species.Finch && dye.Iris == 0x101016 ? 0xc86e18 : dye.Iris;
        int color = Blend(0x332049, jewel, .63f - .94f * y);
        // Dark upper lash shadow and a bright, faceted lower iris.
        if (y < -.4f && r2 < .61f) color = Blend(color, 0xfff7ac, .54f);
        float pupil = pet switch
        {
            Species.BlackCat or Species.Fox => 2.65f,
            Species.Dog or Species.Bear or Species.Duck or Species.Finch => 1.11f,
            _ => 1.59f
        };
        if (x * x * pupil + (y - .15f) * (y - .15f) < .29f)
            color = Blend(0x180e2b, jewel, .11f - .14f * y);

        float u = n.X + .29f, v = y - .33f;
        if (starry ? (Abs(u) + .11f) * (Abs(v) + .10f) < .063f : u * u + v * v < .072f)
            return 0xfffdf6;
        if ((u - .51f) * (u - .51f) + (v - .12f) * (v - .12f) < .013f) return 0xfffdf6;
        float a = Abs(n.X - .355f), b = Abs(y + .32f);
        if ((a + .055f) * (b + .045f) < .017f) return 0xfffbe3;
        return color;
    }
}
