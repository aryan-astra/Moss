using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

internal sealed class PetRenderer : IDisposable
{
    readonly Skeleton rig = new();
    readonly Canvas3D canvas = new();
    Bitmap? frame;
    public PointF Contact { get; private set; }
    public RectangleF Bounds => canvas.Bounds;

    // The returned frame is borrowed until the next render.
    public Bitmap Render(Preferences options, Pose pose, float scale)
    {
        int size = Math.Clamp((int)Round(220 * scale), 32, 1536);
        if (frame?.Width != size)
        {
            frame?.Dispose();
            frame = new(size, size, PixelFormat.Format32bppPArgb);
        }
        pose = pose with { ReducedMotion = options.ReducedMotion || pose.ReducedMotion };
        rig.Solve(options.Pet, pose);
        canvas.Begin(size);
        canvas.Paint(rig, options, pose);
        canvas.Finish(frame, options.Outline);

        var paw = pose.Action switch
        {
            Act.Left => rig.Feet[0],
            Act.Right => rig.Feet[1],
            Act.Build or Act.Kick or Act.Wave => rig.Feet[pose.Direction < 0 ? 0 : 1],
            _ => (rig.Feet[0] + rig.Feet[1]) * .5f
        };
        Contact = Canvas3D.Project(paw);
        if (options.Effects && pose.Action is not (Act.Idle or Act.Sit or Act.Run or Act.Walk or Act.Drag))
        {
            using var g = Graphics.FromImage(frame);
            g.ScaleTransform(size / 220f, size / 220f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Accents.Draw(g, options, pose, Canvas3D.Project(rig.Head), Contact, canvas.Bounds);
        }
        return frame;
    }

    public void Dispose() => frame?.Dispose();
}

internal sealed partial class Canvas3D
{
    static Quaternion Tilt(float angle) => Quaternion.CreateFromAxisAngle(UnitZ, angle);
    bool Wings => pet is Species.Bird or Species.Penguin or Species.Duck or Species.Aviator or Species.Finch;
    bool Feline => pet is Species.Cat or Species.BlackCat;
    bool Duck => pet is Species.Duck or Species.Aviator;
    const int Bill = 0xff9335;
    const int Rose = 0xff9d9d;
    const int Nose = 0x372536 | Enamel;

    public void Paint(Skeleton rig, Preferences options, Pose pose)
    {
        pet = options.Pet;
        airborne = pose.ReducedMotion ? 0 : Math.Clamp(pose.Lift, 0, 1);
        dye = Dyes(pet, options.Coat);
        if (pet is Species.Bean or Species.Octopus)
        {
            SoftBody(rig, pose);
            return;
        }

        float span = pet is Species.Mouse or Species.Finch ? 25 : 34;
        Shadow(rig.Hip, span, .24f);
        Shadow(rig.Chest, span, .20f);
        Shadow(rig.Head, span * .8f, .13f);
        for (int i = 0; i < 4; i++) Shadow(rig.Feet[i], 14, .28f);

        if (Wings) BirdBody(rig);
        else
        {
            Tail(rig);
            Torso(rig);
            for (int i = 0; i < 4; i++) Paw(rig, i);
            if (pet is Species.Dog or Species.BlackCat) Collar(rig);
        }
        Face(rig, pose);
    }

    void Tail(Skeleton rig)
    {
        if (pet is Species.Rabbit or Species.Bear or Species.Panda)
        {
            var q = rig.BodyRotation;
            var puff = rig.Hip + Transform(new Vector3(0, 5, -21), q);
            Oval(puff, new(pet == Species.Rabbit ? 11 : 8), q, pet == Species.Bear ? dye.Fur : dye.Cream);
            return;
        }
        if (pet == Species.Hedgehog) return;

        var spine = rig.Tail;
        float radius = Radius(0);
        for (int i = 1; i < spine.Length; i++)
        {
            float u = i / (spine.Length - 1f);
            float next = Radius(u);
            int band = (pet, i) switch
            {
                (Species.Mouse, _) => Blend(0xca7f6d, 0xffaa95, u),
                (Species.Cat, 4 or 5 or 8 or 9) => dye.Stripe,
                (Species.Cat or Species.Dog or Species.Fox, >= 12) => dye.Cream,
                _ => dye.Fur
            };
            Stroke(spine[i - 1], spine[i], radius, next, band);
            radius = next;
        }

        float Radius(float u) => pet switch
        {
            Species.Fox => 5 + 9 * Sin(PI * u) - 3 * u,
            Species.Dog => 7.9f - 3 * u,
            Species.Mouse => 3.2f - 1.8f * u,
            Species.BlackCat => 5.6f - 2.4f * u,
            _ => 6 - 1.5f * u
        };
    }

    void Torso(Skeleton rig)
    {
        var q = rig.BodyRotation;
        var body = (rig.Hip + rig.Chest) * .5f;
        int fur = dye.Fur;
        (float breadth, float height) = pet switch
        {
            Species.Bear or Species.Panda => (25, 22),
            Species.Mouse => (15, 15),
            Species.Hedgehog => (23, 22),
            Species.BlackCat => (18, 18),
            _ => (21, 20)
        };
        // A continuous coat follows the spine, including during a bow or curl.
        var axis = Normalize(rig.Chest - rig.Hip);
        var side = Normalize(Cross(Transform(UnitY, q), axis));
        var normal = Cross(axis, side);
        if (float.IsFinite(normal.X))
        {
            var rot = Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                side.X, side.Y, side.Z, 0, normal.X, normal.Y, normal.Z, 0,
                axis.X, axis.Y, axis.Z, 0, 0, 0, 0, 1));
            float length = Distance(rig.Hip, rig.Chest) * .5f + height;
            Oval(body, new(breadth, height, length), rot, fur, Mark.Body);
            if (pet == Species.Hedgehog)
                Quills(body, new(breadth, height, length), rot);
        }
        // Rounded haunches and a narrower neck preserve the leg silhouette.
        Oval(rig.Hip, new(breadth, height, height), q, fur, Mark.Haunch);
        float neck = breadth * .77f;
        Stroke(rig.Chest, rig.Head, neck + 1, neck - 1, pet == Species.Hedgehog ? dye.Cream : fur);
    }

    void Paw(Skeleton rig, int i)
    {
        var root = rig.Roots[i];
        var knee = rig.Knees[i];
        var foot = rig.Feet[i];
        var q = rig.BodyRotation;
        bool fore = i < 2;
        int leg = pet switch
        {
            Species.Panda => dye.Stripe,
            Species.Hedgehog => dye.Cream,
            _ => dye.Fur
        };
        int sock = pet switch
        {
            Species.Panda or Species.Fox => dye.Stripe,
            Species.BlackCat => dye.Fur,
            Species.Mouse => 0xef9e88,
            Species.Hedgehog => 0xa96444,
            _ => dye.Cream
        };
        float width = pet switch
        {
            Species.Bear or Species.Panda => 9.5f,
            Species.Mouse => 4.7f,
            Species.Hedgehog => 5.6f,
            Species.BlackCat => 6.3f,
            _ => 7.4f
        };
        Stroke(root, knee, width + (fore ? 1.2f : 3.5f), width, leg);
        Stroke(knee, foot, width, width - .6f, pet == Species.Fox ? sock : leg);
        float length = pet == Species.Rabbit && !fore ? 14 : width + 2.2f;
        var toes = foot + Transform(new Vector3(0, 0, 2), q);
        Oval(toes, new(width + 1, Min(6.2f, width), length), q, sock, Mark.Foot);
        if (!Feline) return;
        for (int j = -1; j <= 1; j++)
            Oval(toes + Transform(new Vector3(j * 3.8f, -1, length - 2.5f - Abs(j)), q),
                new(3.3f, 4.3f, 4), q, sock);
    }

    void Collar(Skeleton rig)
    {
        var q = rig.BodyRotation;
        var collar = Lerp(rig.Chest, rig.Head, .25f);
        bool cat = pet == Species.BlackCat;
        float radius = cat ? 18 : 21;
        Oval(collar, new(radius, 4, radius), q, cat ? 0xbe4951 : 0x207d71);
        var tag = collar + Transform(new Vector3(0, -5, radius + 1), q);
        Oval(tag, new(4.3f, 4.5f, 2), q, 0xffbf43);
        if (cat)
            Oval(tag + Transform(new Vector3(1.5f, 1.3f, 1), q), new(3.1f, 3.4f, 1.4f), q, dye.Stripe);
    }
}
