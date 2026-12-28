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
    readonly HeadsetMask mask = new();
    VectorCanvas? vectors;
    VectorHeadphones? phones;
    WorkArt? desk;
    Preferences? dressed, barePaws;
    double[] commands = [];
    Bitmap? frame;
    public bool LiveFrame { get; private set; }
    public PointF Contact { get; private set; }
    public PointF Head { get; private set; }
    public RectangleF HeadBounds { get; private set; }
    public RectangleF Headphones { get; private set; }
    public HeadsetMask? Headset { get; private set; }
    public RectangleF Bounds { get; private set; }

    // The frame and headset mask are borrowed until the next render.
    public Bitmap Render(Preferences options, Pose pose, float scale, float inside = 0,
        WorkFrame workFrame = default, DesktopReaction reaction = default)
    {
        int size = Math.Clamp((int)Round(220 * scale), 32, 1536);
        if (frame?.Width != size)
        {
            frame?.Dispose();
            frame = new(size, size, PixelFormat.Format32bppPArgb);
        }
        pose = pose with { ReducedMotion = options.ReducedMotion || pose.ReducedMotion };
        if (inside > 0) workFrame = default;
        if (workFrame.Open > 0) reaction = default;
        pose = reaction.Apply(options, pose);
        // Once the keyboard covers the wrists, WorkArt draws the moving
        // mittens. Cache this immutable variant across the whole session.
        var body = options;
        if (options.Mittens && workFrame.Open > .78f)
        {
            if (!ReferenceEquals(dressed, options))
            {
                dressed = options;
                barePaws = options with { Mittens = false };
            }
            body = barePaws!;
        }
        int count = options.Sculpted ? 0 : LiveArt.Record(body, pose, ref commands);
        LiveFrame = count > 0;
        if (LiveFrame)
        {
            vectors ??= new();
            vectors.Paint(frame, commands.AsSpan(0, count), options, pose, inside);
            Head = vectors.Head;
            Contact = vectors.Contact;
            HeadBounds = vectors.HeadBounds;
            Bounds = vectors.Bounds;
            Headphones = pose.Listening
                ? (phones ??= new()).Draw(frame, Head, HeadBounds, pose, mask)
                : RectangleF.Empty;
            if (!Headphones.IsEmpty) Bounds = RectangleF.Union(Bounds, Headphones);
        }
        else
        {
            // Keep the original 3D style available, including on Windows
            // installations where the system script engine is unavailable.
            rig.Solve(options.Pet, pose, options.Guest ? options.Breed : null);
            canvas.Begin(size, inside);
            canvas.Material(options, pose);
            Head = canvas.ProjectHead(rig.Head);
            canvas.Paint(rig, body, pose);
            Headphones = pose.Listening ? canvas.DrawHeadphones(rig, pose, mask) : RectangleF.Empty;
            canvas.Finish(frame, options.Outline);

            var paw = pose.Action switch
            {
                Act.Left => rig.Feet[0],
                Act.Right => rig.Feet[1],
                Act.Both or Act.Drag => rig.GripContact(pose),
                Act.Build or Act.Kick or Act.Wave => rig.Feet[pose.Direction < 0 ? 0 : 1],
                _ => (rig.Feet[0] + rig.Feet[1]) * .5f
            };
            Contact = Canvas3D.Project(paw);
            HeadBounds = canvas.HeadBounds;
            Bounds = canvas.Bounds;
        }
        Headset = Headphones.IsEmpty ? null : mask;
        if (options.Effects && pose.Action is not (Act.Idle or Act.Sit or Act.Walk or Act.Drag) &&
            (pose.Action != Act.Run || options.Anime && !pose.ReducedMotion))
        {
            using var g = Graphics.FromImage(frame);
            g.ScaleTransform(size / 220f, size / 220f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Accents.Draw(g, options, pose, Head, Contact, Bounds);
        }
        ReactionArt.Draw(frame, options, pose, reaction, Head, Bounds);
        if (workFrame.Open > 0)
            Bounds = RectangleF.Union(Bounds, (desk ??= new()).Draw(frame, options, pose, workFrame, LiveFrame));
        return frame;
    }

    public void Dispose()
    {
        desk?.Dispose();
        phones?.Dispose();
        vectors?.Dispose();
        frame?.Dispose();
    }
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
        PrepareModel(options);
        Dress(options);
        affection = rig.Blush;
        float airborne = pose.ReducedMotion ? 0 : Math.Clamp(pose.Lift, 0, 1);
        shadowWeight = (1 - airborne) * (1 - airborne);
        shadowRise = airborne * (pose.Action == Act.Jump ? Choreography.JumpHeight : 28);
        if (shelter > 0)
        {
            // Sink the center of mass into the resting surface. This also
            // grounds the two soft bodies, whose feet follow separate rigs.
            var seat = Lerp(rig.Chest, rig.Hip, .55f);
            seat.Y = 4;
            Shadow(seat, pet is Species.Mouse or Species.Finch ? 34 : 46, .38f * shelter);
        }
        switch (family)
        {
            case Family.Tidepool: Tidepool(rig, pose); return;
            case Family.Visitor: Visitor(rig, pose); return;
            case Family.Friend: Friend(rig, pose); return;
        }
        if (pet is Species.Bean or Species.Octopus)
        {
            SoftBody(rig, pose);
            Neckwear(rig);
            if (anime) HairClip(rig);
            return;
        }

        float span = pet is Species.Mouse or Species.Finch ? 25 : 34;
        Shadow(rig.Hip, span, .24f);
        Shadow(rig.Chest, span, .20f);
        Shadow(rig.Head, span * .8f, .13f);
        for (int i = Wings ? 2 : 0; i < 4; i++)
        {
            var foot = rig.Feet[i];
            float pressure = Math.Clamp((24 - foot.Y) / 17, 0, 1);
            Shadow(foot, 14, .08f + .14f * pressure);
            // A small, darker contact patch fades when a foot lifts.
            if (foot.Y < 11) Shadow(foot, 8, .22f * Math.Clamp((11 - foot.Y) * .2f, 0, 1));
        }

        if (Wings) BirdBody(rig);
        else
        {
            if (family == Family.Cat) CatTail(rig, pose);
            else if (family == Family.Dog) DogTail(rig, pose);
            else Tail(rig);
            Torso(rig);
            for (int i = 0; i < 4; i++) Paw(rig, pose, i);
            if (anime && outfit == Outfit.None && (pet == Species.Dog || Feline && !guest)) Collar(rig);
        }
        Neckwear(rig);
        if (family == Family.Cat) CatFace(rig, pose);
        else if (family == Family.Dog) DogFace(rig, pose);
        else Face(rig, pose);
        if (anime) HairClip(rig);
    }

    void Tail(Skeleton rig)
    {
        if (pet is Species.Rabbit or Species.Bear or Species.Panda)
        {
            var q = rig.BodyRotation;
            var puff = rig.Hip + Transform(new Vector3(0, 5, -21), q);
            Oval(puff, new(pet == Species.Rabbit ? 11 : 8), q, pet == Species.Bear ? dye.Fur : dye.Cream, Mark.Fur);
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
                (Species.Fox, >= 12) => dye.Cream,
                _ => dye.Fur
            };
            // Nest the shared end caps to keep adjacent color bands from
            // fighting for depth on the outside of a bend.
            Stroke(spine[i - 1], spine[i], radius - .04f, next, band);
            radius = next;
        }

        float Radius(float u) => pet switch
        {
            Species.Fox => 5 + 9 * Sin(PI * u) - 3 * u,
            Species.Mouse => 3.2f - 1.8f * u,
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
            Species.Cat or Species.BlackCat when !anime && ShortCoat => (17.7f, 17),
            Species.BlackCat when breed is "tiger" or "lion" => (23, 21),
            Species.BlackCat => guest ? (16, 17) : (18, 18),
            Species.Cat when breed is "persian" or "shorthair" or "fold" => (24, 21),
            Species.Cat when breed == "sphynx" => (17, 18),
            Species.Dog when breed is "pug" or "spitz" or "retriever" => (23, 22),
            Species.Dog when breed == "dachshund" => (17, 16),
            _ => (21, 20)
        };
        // A continuous coat follows the spine, including during a bow or curl.
        var axis = Normalize(rig.Chest - rig.Hip);
        // Use the lateral axis through a rear-up. Up and the spine can
        // briefly become parallel, flipping the belly onto the back.
        var lateral = Transform(UnitX, q);
        var side = Normalize(lateral - axis * Dot(lateral, axis));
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
        // When seated, the belly settles onto the same patch as the
        // haunches. This joins the forelegs without drawing an extra foot.
        if (!anime && Feline && rig.Seat > 0)
        {
            float settle = rig.Seat;
            var seat = Lerp(rig.Hip, rig.Chest, .48f) - UnitY * (10 * settle);
            var cushion = new Vector3(breadth * 1.04f, 15.5f, 20.5f);
            Oval(seat, cushion * (.35f + .65f * settle), q, fur);
        }
        // Rounded haunches and a narrower neck preserve the leg silhouette.
        Oval(rig.Hip, new(breadth, height, height), q, fur, Mark.Haunch);
        float neck = breadth * (pet is Species.Bear or Species.Panda ? .60f : Feline && !anime ? .89f : .77f);
        int bib = pet switch
        {
            Species.Hedgehog or Species.Fox or Species.Dog => dye.Cream,
            Species.Panda => dye.Stripe,
            _ => fur
        };
        Stroke(rig.Chest, rig.Head, neck + 1, neck - 1, bib);
    }

    void Paw(Skeleton rig, Pose pose, int i)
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
            Species.Panda => dye.Stripe,
            Species.Fox when breed != "wolf" => dye.Stripe,
            Species.BlackCat when breed == null => dye.Fur,
            Species.Cat when breed == "sphynx" => Blend(dye.Fur, 0xec9199, .45f),
            Species.Mouse => 0xef9e88,
            Species.Hedgehog => 0xa96444,
            _ => dye.Cream
        };
        float width = pet switch
        {
            Species.Bear or Species.Panda => 9.5f,
            Species.Mouse => 4.7f,
            Species.Hedgehog => 5.6f,
            Species.BlackCat when breed != null => 8.1f,
            Species.BlackCat => 6.3f,
            _ => 7.4f
        };
        if (!anime)
        {
            RoundedPaw(rig, i, !Feline ? width : Min(7.75f, width), leg, sock);
            return;
        }
        float stroke = rig.HandReach(i);
        float socket = width + (fore ? 1.25f : 3.7f);
        Stroke(root, knee, socket, width, leg);
        if (fore && Shirt) Sleeve(root, knee, width);
        if (!fore)
        {
            // Carry the haunch down the thigh, leaving a slimmer hock
            // between the hindquarter and its supporting paw.
            var thigh = Lerp(root, knee, .36f);
            Oval(thigh, new(socket + 1.1f, socket + 2.4f, socket + 1.1f), q, leg, Mark.Fur);
        }
        Stroke(knee, foot, width - .04f, width * .78f, pet == Species.Fox ? sock : leg);
        if (fore && mittens)
        {
            Mitten(knee, foot, width + 1.8f);
            return;
        }
        // Rotate the toes up the wall or toward the viewer on a raised paw.
        // In either case the contact point stays on the wrist.
        if (pose.Travel == TravelMode.Climb)
            q *= Quaternion.CreateFromAxisAngle(UnitX, -1.41f * pose.Lift);
        else if (stroke > 0)
        {
            float bearing = Math.Clamp((foot.X - knee.X) / 16, -1, 1);
            float up = Math.Clamp((foot.Y - 8) / 28, 0, 1);
            var palm = Quaternion.CreateFromAxisAngle(Toward, -bearing * 1.19f)
                * Quaternion.CreateFromAxisAngle(UnitX, -1.83f);
            q = Quaternion.Slerp(q, palm, up * stroke);
        }
        else if (fore && pose.Action is Act.Wave or Act.Groom or Act.Both or Act.Left or Act.Right)
        {
            float lift = Math.Clamp((foot.Y - 15) / 26, 0, 1);
            q *= Quaternion.CreateFromAxisAngle(UnitX, -1.3f * lift);
        }
        bool rabbit = pet == Species.Rabbit;
        float length = rabbit && !fore ? 14 : width + 2.2f;
        var toes = foot + Transform(new Vector3(0, 0, 2 - 2 * stroke), q);
        float height = Min(6.2f, width);
        Oval(toes, new(width + 1, height, length), q, sock, Mark.Foot);
        bool small = pet is Species.Mouse or Species.Hedgehog;
        bool pads = !rabbit && !small && Dot(Transform(-UnitY, q), Toward) > -.16f;
        float tip = small ? 2.5f : Min(4.5f, .54f * width);
        int pad = pet is Species.Fox or Species.Panda ? 0xa96a5f : 0xf58e8c;
        if (pads)
            Oval(toes + Transform(new Vector3(0, -height + .45f, -.6f), q),
                new(width * .59f, 1.2f, 3.55f), q, pad);
        for (int j = -1; j <= 1; j++)
        {
            var toe = toes + Transform(new Vector3(j * width * .59f, -1 - stroke * 1.4f,
                length - 2.3f - Abs(j) - stroke), q);
            Oval(toe, new(width * .41f, tip + .3f, tip), q, sock);
            if (pads)
                Oval(toe - Transform(UnitY * tip, q), new(width * .22f, .85f, tip * .47f), q, pad);
        }
    }

    // A single taper follows the bend. Its end cap is the fingertip the
    // input code tracks. No independent pads can flip toward the camera.
    void RoundedPaw(Skeleton rig, int index, float width, int coat, int sock)
    {
        bool fore = index < 2;
        var root = rig.Roots[index];
        var joint = rig.Knees[index];
        var tip = rig.Feet[index];
        float reach = rig.HandReach(index);
        var straight = (root + tip) * .5f;
        var bow = (joint - straight) * (fore ? .63f + .25f * reach : .68f);
        if (Feline) bow *= 1 - .84f * rig.Seat;
        var mid = straight + bow;
        var upper = Lerp(root, straight, .5f) + .75f * bow;
        var lower = Lerp(straight, tip, .5f) + .75f * bow;
        float shoulder = width * (fore ? 1.42f : 1.72f);
        float cuff = width * (.92f - reach * .11f);
        float end = Min(6.4f, width * .86f) + .45f * reach;
        if (Feline)
        {
            if (ShortCoat || catKind is CatKind.Sphynx or CatKind.Bengal or CatKind.Fold)
                sock = coat;
            else if (catKind != CatKind.Munchkin) sock = Blend(coat, sock, .56f);
        }
        Stroke(root, upper, shoulder, width * (fore ? 1.23f : 1.43f), coat);
        Stroke(upper, mid, width * (fore ? 1.23f : 1.43f), width * 1.05f, coat);
        if (fore && Shirt) Sleeve(root, mid, width);
        Stroke(mid, lower, width * 1.05f, cuff, pet == Species.Fox ? sock : coat);
        Stroke(lower, tip, cuff, end, sock);
        if (fore && mittens) Mitten(mid, tip, width + 1.2f);
        else if (fore && Feline && reach > 0)
        {
            // Turn the pad toward the viewer during a high catch. The
            // reaching hand stays centered on the rig's contact point.
            float open = Choreography.Ease((tip.Y - rig.Head.Y + 5) / 18) * reach;
            if (open > .03f)
            {
                float r = end * open;
                var pad = tip + Toward * (end - .5f * open);
                int pink = (pet == Species.BlackCat ? 0xc47f8b : 0xf38b96) | Solid;
                Oval(pad + Down * (.13f * r), new Vector3(.48f, .36f, .27f) * r, Quaternion.Identity, pink);
                for (int toe = -1; toe <= 1; toe++)
                {
                    var center = pad + (Right * (.51f * toe) - Down * (.55f - .16f * Abs(toe))) * r;
                    Oval(center - Toward * (.1f * r), new(.18f * r), Quaternion.Identity, pink);
                }
            }
        }
        else if (!fore && pet == Species.Rabbit)
            Oval(tip + Transform(UnitZ * 4, rig.BodyRotation), new(width, 5.7f, 11), rig.BodyRotation, sock);
    }

    void Collar(Skeleton rig)
    {
        var q = rig.BodyRotation;
        var collar = Lerp(rig.Chest, rig.Head, .27f);
        bool cat = pet == Species.BlackCat;
        float radius = cat ? 18 : 21;
        Oval(collar, new(radius, 4, radius), q, Solid | (cat ? 0xbe4951 : 0x207d71));
        var tag = collar + Transform(new Vector3(0, -5, radius + 1), q);
        Oval(tag, new(4.3f, 4.5f, 2), q, 0xffbf43);
        if (pet == Species.Cat)
        {
            var z = Transform(UnitZ, q);
            Oval(tag + z * 2, new(1.1f, 1.1f, .7f), q, 0x8e5022);
            Stroke(tag + z * 2, tag + Transform(new Vector3(0, -3.6f, 1.6f), q), .6f, .36f, 0x8e5022);
        }
        if (cat)
            Oval(tag + Transform(new Vector3(1.5f, 1.3f, 1), q), new(3.1f, 3.4f, 1.4f), q, Solid | dye.Stripe);
    }
}
