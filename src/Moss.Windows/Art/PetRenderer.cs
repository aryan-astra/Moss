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
        // Keep the live voice separate from the scripted greeting and naps.
        // Reduced motion holds one expression through a phrase.
        if (pose.Speech != 0)
        {
            bool quiet = pose.Speech is not (> 0 and <= 1) || inside > 0 || pose.Drowsiness > 0 ||
                pose.Action is Act.Lie or Act.Sleep or Act.Wake or Act.Yawn or Act.Speak ||
                reaction.Visible(options, pose);
            pose = pose with { Speech = quiet ? 0 : pose.ReducedMotion ? .68f : pose.Speech };
        }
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
                ? (phones ??= new()).Draw(frame, Head, HeadBounds, pose, mask, vectors.HeadTurn)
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
        bool actionEffects = pose.Action is not (Act.Idle or Act.Sit or Act.Walk or Act.Drag) &&
            (pose.Action != Act.Run || options.Anime && !pose.ReducedMotion);
        if (options.Effects && (actionEffects || pose.Speech > 0 && !pose.ReducedMotion))
        {
            using var g = Graphics.FromImage(frame);
            g.ScaleTransform(size / 220f, size / 220f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Accents.Draw(g, options, pose, Head, Contact, Bounds, HeadBounds);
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
        Dress(options, rig);
        affection = rig.Blush;
        ground.SetMotion(pose, options.ReducedMotion);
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
            case Family.Assistant:
                switch (breed)
                {
                    case "clippy": PaperClip(rig, pose); break;
                    case "dot": RedDot(rig, pose); break;
                    case "merlin": Wizard(rig, pose); break;
                    case "f1": Robot(rig, pose); break;
                }
                return;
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
            if (anime && outfit == Outfit.None && (pet == Species.Dog && breed != "rocky" || Feline && !guest)) Collar(rig);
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
            Species.Dog when breed == "rocky" => (18, 18),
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
            // Ease the fabric over the neck and the rounded belly, keeping
            // the knitted rows in the same moving frame as the spine.
            var radii = new Vector3(breadth, height, length);
            if (Shirt)
            {
                float drape = Feline ? 2 + 2.5f * rig.Seat : 1.4f;
                radii += new Vector3(1.65f, drape, 1.25f);
                body -= normal * (drape * .64f);
            }
            Oval(body, radii, rot, fur, Mark.Body);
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
            Oval(seat, cushion * ((.35f + .65f * settle) * (Shirt ? .78f : 1)), q, fur);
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
        if (Shirt) neck *= .72f;
        Stroke(rig.Chest, rig.Head, neck + 1, neck - 1, bib);
    }

    void Paw(Skeleton rig, Pose pose, int i)
    {
        var root = rig.Roots[i];
        var tip = rig.Feet[i];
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
            Species.BlackCat when catKind is CatKind.Soot or CatKind.Midnight => dye.Fur,
            Species.Cat when catKind is CatKind.Sphynx or CatKind.Bengal or CatKind.Fold => dye.Fur,
            Species.Cat when catKind == CatKind.Ragdoll => dye.Stripe,
            Species.Mouse => breed == "possum" ? 0xffb7b0 : 0xef9e88,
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
        // Round the bend without pulling an extended elbow back through
        // the chest. The hock and wrist are slimmer than the foot itself.
        float reach = rig.HandReach(i);
        var straight = (root + tip) * .5f;
        float bend = fore ? .64f + .36f * reach : .68f;
        if (Feline) bend *= 1 - .84f * rig.Seat * (1 - reach);
        var bow = (rig.Knees[i] - straight) * bend;
        var joint = straight + bow;
        var upper = Lerp(root, joint, .5f) + .15f * bow;
        var wrist = Lerp(joint, tip, .6f) + .12f * bow;
        float shoulder = width * (fore ? 1.27f : 1.69f);
        float elbow = width * (.92f - .08f * reach);
        float cuff = width * (.69f - .05f * reach);
        float muscle = width * (fore ? 1.07f : 1.35f);
        Stroke(root, upper, shoulder, muscle, leg);
        Stroke(upper, joint, muscle, elbow, leg);
        if (fore && Shirt) Sleeve(root, joint, width);
        else
        {
            var axis = joint - root;
            if (axis.LengthSquared() > .01f)
                Oval(upper, new(muscle * 1.06f, axis.Length() * .52f + width * .6f, muscle * 1.06f),
                    CuffRotation(Normalize(axis)), leg, PawSurface);
        }
        int fur = pet == Species.Fox && breed != "wolf" ? sock : leg;
        Stroke(joint, wrist, elbow, cuff, fur);
        Stroke(wrist, tip, cuff, cuff * .88f, fur);
        if (Feline && catKind is CatKind.Tabby or CatKind.Tiger or CatKind.Fold)
        {
            // Short arcs of the flank stripes wrap around the outside of
            // each forearm. Their orientation follows the moving bone.
            var axis = wrist - joint;
            float length = axis.Length();
            if (length > 1)
            {
                axis /= length;
                var side = Transform(i % 2 == 0 ? -UnitX : UnitX, rig.BodyRotation);
                var outwards = side - Dot(side, axis) * axis;
                var stripe = Lerp(joint, wrist, .38f) + .85f * outwards;
                float radius = elbow + (cuff - elbow) * .38f;
                Oval(stripe, new(radius, Min(2.1f, length * .21f), radius), CuffRotation(axis),
                    dye.Stripe);
            }
        }
        if (fore && mittens) Mitten(joint, tip, width + 1.5f);
        else PawTip(rig, pose, i, wrist, width * (fore ? 1.05f : 1.09f), sock);
    }

    // CatPattern and DogPattern shade a smooth coat. The other species
    // carry the same fine grain on their feet as on their bodies.
    Mark PawSurface => family is Family.Cat or Family.Dog ? Mark.None : Mark.Foot;

    // Local +Z points through the toes and -Y is the palm. The heel, toes
    // and pads turn as one around the contact point used by the pointer.
    void PawTip(Skeleton rig, Pose pose, int index, Vector3 wrist, float radius, int sock)
    {
        var tip = rig.Feet[index];
        var q = rig.BodyRotation;
        float lift = rig.HandReach(index);
        if (pose.Action is Act.Wave or Act.Groom && index == (pose.Direction < 0 ? 0 : 1))
        {
            // Moss rests its hands above the floor. Wait for this one to
            // leave the cheek before rolling it over into a wave.
            lift = pet == Species.Bean ? Choreography.Ease((tip.Y - rig.Head.Y + 14) / 13) : 1;
        }
        float open = lift * Choreography.Ease((tip.Y - 9) / 21);
        if (pose.Travel == TravelMode.Climb)
            q *= Quaternion.CreateFromAxisAngle(UnitX, -1.41f * pose.Lift);
        else if (Feline && rig.HandReach(index) > 0)
        {
            // Curl the toes toward the held object, with the pads down
            // and inward even when one wrist sits higher in profile.
            float inward = (index == 0 ? 1 : -1) * lift;
            q *= Quaternion.CreateFromYawPitchRoll(.32f * inward, -.12f * lift, .45f * inward);
            open = 0;
        }
        else if (open > 0)
        {
            // A partial inward turn exposes the near palm in profile.
            // In a rear view the pads disappear behind the paw itself.
            float turn = -.43f * Transform(UnitZ, q).X;
            var arm = Transform(tip - wrist, Quaternion.Conjugate(q));
            float curl = .74f * Atan2(arm.X, Max(5, arm.Y));
            q *= Quaternion.CreateFromYawPitchRoll(turn * open, -1.91f * open, 0)
                * Quaternion.CreateFromAxisAngle(UnitY, curl * open);
        }

        bool rabbit = pet == Species.Rabbit;
        bool bean = pet == Species.Bean;
        float length = rabbit && index >= 2 ? 11.8f : radius * .98f;
        float thick = bean ? .85f * radius : Min(6, radius * .72f);
        var center = tip + Transform(UnitZ * (1 - open) * (rabbit && index >= 2 ? 3.5f : 1.3f), q);
        Vector3 At(float x, float y, float z) => center + Transform(new Vector3(x * radius, y * thick, z * length), q);
        Oval(center, new(radius, thick, length), q, sock, PawSurface);

        bool pads = !rabbit && Dot(Transform(-UnitY, q), Toward) > -.18f;
        int pad = (pet switch
        {
            Species.BlackCat => 0xe591a3,
            Species.Fox or Species.Panda or Species.Bear => 0xb56b69,
            Species.Bean => 0xe99755,
            Species.Dog => 0xe88080,
            _ => 0xf4808c
        }) | Solid;
        if (pads)
        {
            Oval(At(0, -.95f, -.11f), new(radius * .38f, thick * .24f, radius * .34f), q, pad);
            for (int side = -1; side <= 1; side += 2)
                Oval(At(side * .235f, -.9f, -.28f), new(radius * .26f, thick * .22f, radius * .23f), q, pad);
        }
        for (int toe = -1; toe <= 1; toe++)
        {
            var digit = At(.59f * toe, -.19f, .81f - .15f * Abs(toe));
            Oval(digit, new(radius * .37f, thick * .66f, radius * .45f), q, sock, PawSurface);
            if (pads)
                Oval(digit - Transform(UnitY * (.64f * thick), q),
                    new(radius * .185f, thick * .17f, radius * .215f), q, pad);
        }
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
