using System.Numerics;
using Moss.Core;
using static System.Numerics.Vector3;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class Canvas3D
{
    // Hair ornaments use the same depth test as the ears, fur and headphones.
    void HairClip(Skeleton rig)
    {
        switch (pet)
        {
            case Species.Cat:
                var clip = Pin(new(-17, 16, 16));
                var turn = rig.HeadRotation * Tilt(.53f);
                Vector3 Bar(float x, float y, float z = 0) => clip + Transform(new Vector3(x, y, z), turn);
                Stroke(Bar(-6, 0), Bar(6, 0), 1.65f, 1.65f, 0x168c85);
                Stroke(Bar(-6, .4f, .6f), Bar(6, .4f, .6f), 1.18f, 1.18f, 0x7fefde);
                Star(Bar(-1, 0, 2), turn, 5);
                break;
            case Species.Bean:
                Blossom(new(-19, 20, 23), 1.03f, 0xfff4db);
                break;
            case Species.Octopus:
                Star(Pin(new(-21, 17, 16)), rig.HeadRotation * Tilt(.3f), 7);
                break;
            case Species.Mouse:
                Blossom(new(18, 16, 7), .82f, 0xff829d);
                break;
            case Species.Rabbit:
                var q = rig.HeadRotation * Tilt(-.37f + .6f * rig.Ear);
                var knot = Pin(new(16, 24, 9));
                Vector3 Bow(float x, float y, float z = 0) => knot + Transform(new Vector3(x, y, z), q);
                for (int s = -1; s <= 1; s += 2)
                {
                    Stroke(knot, Bow(8 * s, .7f), 1.9f, 5.4f, 0xf15578);
                    Stroke(Bow(1.1f * s, 0, 1), Bow(7 * s, .3f, 4.4f), .8f, 1.4f, 0xbd395e);
                    Stroke(Bow(2 * s, -1, -.8f), Bow(s * 5, -7), 1.35f, 2.06f, 0xe5516b);
                }
                Oval(Bow(0, 0, 2), new(3.5f, 3.9f, 3.1f), q, 0xff96a3);
                break;
        }

        Vector3 Pin(Vector3 offset) => rig.Head + Transform(offset * rig.Squash, rig.HeadRotation);

        void Star(Vector3 center, Quaternion rot, float size)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = MathF.Tau * i / 5;
                var point = center + Transform(new Vector3(Sin(a), Cos(a), 0) * size, rot);
                Stroke(center, point, size * .53f, size * .12f, 0xffc338);
            }
            Oval(center + Transform(new Vector3(-1, .6f, size * .44f), rot), new(size * .18f), rot, 0xfff8c6 | Shine);
        }

        void Blossom(Vector3 offset, float size, int petals)
        {
            var center = Pin(offset);
            for (int i = 0; i < 5; i++)
            {
                float a = MathF.Tau * i / 5;
                var rot = rig.HeadRotation * Tilt(a);
                var point = center + Transform(UnitY * (4.5f * size), rot);
                Oval(point, new Vector3(3.1f, 4.3f, 2.45f) * size, rot, petals);
            }
            Oval(center + Transform(UnitZ * 2, rig.HeadRotation), new(3.7f * size), rig.HeadRotation, 0xffb834);
        }
    }
}
