using Moss.Core;
using Moss.Windows;
using System.Numerics;
using static PortraitChecks;

internal static class LiveChecks
{
    public static void Run()
    {
        CheckContactShadows();
        CheckCoatGradient();
        CheckImpact();
        using var art = new PetRenderer();
        CheckJump(art);
        var portraits = new List<int[]>();
        foreach (var companion in Roster.Companions)
        foreach (bool anime in new[] { false, true })
        {
            var options = companion.Select(new() { Anime = anime, Effects = false, Outline = false });
            if (Roster.Current(options) != companion)
                throw new Exception($"Wrong artwork selection for {companion.Name}");
            string label = $"{companion.Name} ({(anime ? "anime" : "original")})";
            int[] Frame(Pose pose, Coat coat = Coat.Natural)
            {
                var pixels = Copy(art.Render(options with { Coat = coat }, pose, .56f));
                if (!art.LiveFrame) throw new Exception($"Missing vector drawing for {label}. {LiveArt.Failure}");
                if (art.HeadBounds.IsEmpty || !art.Bounds.Contains(art.Head) || art.Contact.IsEmpty)
                    throw new Exception($"Missing gesture anchors for {label} during {pose.Action}");
                return pixels;
            }

            var portrait = Frame(new());
            var restingPaw = art.Contact;
            foreach (var styled in new[] {
                options with { CoatColor = "#009cc6" }, options with { EarColor = "#f00079" },
                options with { EyeColor = "#00cc22" }, options with { EyeSize = 1.25f },
                options with { EarSize = .75f }
            })
            {
                var edited = Copy(art.Render(styled, new(), .56f));
                if (!art.LiveFrame || portrait.AsSpan().SequenceEqual(edited))
                    throw new Exception($"Missing native appearance change for {label} {styled}. {LiveArt.Failure}");
            }
            if (!portrait.AsSpan().SequenceEqual(Frame(new())))
                throw new Exception($"Failed to restore native appearance for {label}");
            if (options.Pet is Species.Cat or Species.BlackCat)
                LiveCatChecks.Run(art, options, label);
            CheckSeatedNap(art, options, label);
            foreach (var act in new[] { Act.Left, Act.Right, Act.Both, Act.Drag })
            {
                // Exercise the native adapter through to a painted limb. A
                // blink, head turn or an overlay translation cannot pass.
                var reach = new Pose(act, Progress: .43f, AimX: 20, AimY: 0);
                Frame(reach);
                PointF right = art.Contact;
                if (act != Act.Drag)
                {
                    CheckImpact(art, options, reach, label, Vector2.UnitX);
                    CheckImpact(art, options, reach, label, -Vector2.UnitY);
                }
                Frame(reach with { AimX = -20 });
                PointF left = art.Contact;
                if (right.X - left.X < 26 || right.X < restingPaw.X + 4 || left.X > restingPaw.X - 4)
                    throw new Exception($"Short {act} reach for {label}: {left}, {restingPaw}, {right}");
            }
            if (portraits.Any(p => portrait.AsSpan().SequenceEqual(p)))
                throw new Exception($"Duplicate portrait for {label}");
            portraits.Add(portrait);
            if (portrait.AsSpan().SequenceEqual(Frame(new(Blink: 1))))
                throw new Exception($"No blink for {label}");
            if (options.Pet == Species.Finch &&
                portrait.Count(Gold) < .65 * portrait.Count(c => c >>> 24 == 255))
                throw new Exception($"Canary lost its yellow plumage for {label}");

            var coats = new List<int[]> { portrait };
            foreach (var coat in Enum.GetValues<Coat>())
            {
                if (coat == Coat.Natural) continue;
                var swatch = Frame(new(), coat);
                if (coats.Any(p => swatch.AsSpan().SequenceEqual(p)) != (options.Pet == Species.Finch))
                    throw new Exception($"Unexpected {coat} swatch for {label}");
                coats.Add(swatch);
            }

            // Adjacent animation samples must not snap to a fixed set of poses.
            var running = new List<int[]>();
            for (int step = 0; step < 8; step++)
            {
                var pixels = Frame(Choreography.Preview(Act.Run, .22f + step / 60f, 1.1f));
                if (running.Any(p => pixels.AsSpan().SequenceEqual(p)))
                    throw new Exception($"Repeated stride frame for {label} at {step}");
                running.Add(pixels);
            }

            foreach (var act in Enum.GetValues<Act>())
            {
                var pose = Choreography.Preview(act, .43f * Choreography.Duration(act), -.75f);
                var pixels = Frame(pose);
                int w = (int)Math.Sqrt(pixels.Length);
                if (pixels.Count(c => c >>> 24 == 255) < pixels.Length / 40)
                    throw new Exception($"Missing body for {label} during {act}");
                for (int i = 0; i < w; i++)
                    if ((pixels[i] | pixels[^(1 + i)] | pixels[i * w] | pixels[(i + 1) * w - 1]) != 0)
                        throw new Exception($"Clipped {label} during {act}");
            }
            for (int i = 0; i < 8; i++)
                HeadphoneChecks.CheckTarget(art, options, new(Heading: i * MathF.Tau / 8, Listening: true), .56f);
            AnimeChecks.CheckHeadset(art, options);
            if (!portrait.AsSpan().SequenceEqual(Frame(new())) || art.Headset != null)
                throw new Exception($"Stale pixels or headset after animating {label}");
        }
    }

    static void CheckSeatedNap(PetRenderer art, Preferences options, string label)
    {
        int[] Frame(Pose pose) => Copy(art.Render(options, pose, .56f));
        var sit = new Pose(Act.Sit, Time: .25f, Progress: 1, Seated: 1, Resting: 0);
        var sitting = Frame(sit);
        float head = art.Head.Y, height = art.Bounds.Height;
        var sleep = sit with { Action = Act.Sleep };
        var nap = Frame(sleep);
        if (art.Bounds.Height < .84f * height || Math.Abs(head - art.Head.Y) > 7 ||
            nap.AsSpan().SequenceEqual(sitting) || nap.AsSpan().SequenceEqual(Frame(new(Act.Lie, .25f, 1))))
            throw new Exception($"Lost the seated silhouette during sleep for {label}");

        // Compare the complete painting at each join, including ears,
        // folded paws and the closed lids. A live nap may skip the yawn.
        var sleepy = sit with { Drowsiness = 1, Blink = 1, StrideDistance = 24, TravelWeight = 0 };
        foreach (var pose in new[] { sleepy, sleepy with { Action = Act.Yawn },
            sleepy with { Action = Act.Sleep }, sleep with { Action = Act.Wake, Progress = 0 } })
            if (!nap.AsSpan().SequenceEqual(Frame(pose)))
                throw new Exception($"Seated sleep jumped at {pose.Action} for {label}");

        var yawn = sit with { Action = Act.Yawn, Progress = .45f };
        Frame(yawn);
        if (art.Bounds.Height < .84f * height || Math.Abs(head - art.Head.Y) > 7)
            throw new Exception($"Yawn flattened {label}");
        var still = sleep with { ReducedMotion = true };
        if (nap.AsSpan().SequenceEqual(Frame(sleep with { Time = 1.6f })) ||
            !Frame(still).AsSpan().SequenceEqual(Frame(still with { Time = 1.6f })))
            throw new Exception($"Missing breathing or reduced-motion guard for {label}");
    }

    static void CheckJump(PetRenderer art)
    {
        var midnight = new Preferences { Pet = Species.BlackCat, Guest = true, Outline = false, Effects = false };
        float HeadHeight(float age, bool still = false)
        {
            art.Render(midnight, new(Act.Jump, Progress: age / .58f, ReducedMotion: still), .56f);
            return art.Head.Y;
        }

        // Isolate compression from the flight arc and the tucking legs.
        float neutral = HeadHeight(.28f);
        if (HeadHeight(.05f) < neutral + 3 || HeadHeight(.52f) < neutral + 3 ||
            HeadHeight(.05f, true) != HeadHeight(.28f, true))
            throw new Exception("Jump compression skipped takeoff, landing or reduced motion");

        var image = art.Render(midnight, new(Act.Jump, Heading: MathF.PI / 2, Lift: .5f), 1);
        var rows = Enumerable.Range(153, 30);
        float opacity = rows.Sum(y => image.GetPixel(110, y).A);
        float center = rows.Sum(y => (y + .5f) * image.GetPixel(110, y).A) / opacity;
        if (opacity == 0 || Math.Abs(center - (147 + Choreography.JumpHeight / 2)) > 1)
            throw new Exception($"Ground shadow moved with the jumping window ({center:F1})");
    }

    static void CheckImpact()
    {
        using var sheet = new Bitmap(220, 220);
        using var g = Graphics.FromImage(sheet);
        var strike = new Pose(Act.Both, AimY: -20, Progress: .4f);
        var prefs = new Preferences { Effects = true };
        var face = new PointF(110, 108);
        var tip = new PointF(110, 65);
        Accents.Draw(g, prefs, strike, face, tip, RectangleF.Empty);
        var marks = Copy(sheet);
        if (!marks.Any(pixel => pixel != 0) || marks.Skip(65 * 220).Any(pixel => pixel != 0))
            throw new Exception("An overhead strike did not send the glint away from the face");
        g.Clear(Color.Transparent);
        Accents.Draw(g, prefs, strike with { Progress = Choreography.OpenPawsAt }, face, tip, RectangleF.Empty);
        if (Copy(sheet).Any(pixel => pixel != 0))
            throw new Exception("The impact glint stayed frozen over a held paw");
    }

    static void CheckContactShadows()
    {
        // Isolate a far toe from the broad body shadow. The last recorded
        // foot must never replace the paw used for a gesture.
        using var canvas = new VectorCanvas();
        using var frame = new Bitmap(220, 220, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        double[] stream = [
            1, 2, 50, 120, 3, 59, 120, 3, 59, 145, 3, 50, 145, 5, 6, 0xff050508,
            8, 2, 55, 124, 0,
            8, 3, 55, 145, 1,
            0
        ];
        int Render(float pressure, float lift = 0)
        {
            stream[^2] = pressure;
            canvas.Paint(frame, stream, new() { Outline = false }, new(Lift: lift), 0);
            if (canvas.Contact != new PointF(55, 124) || canvas.Bounds.Bottom >= 148)
                throw new Exception("Planted feet changed gesture targets or body bounds");
            return frame.GetPixel(55, 148).A;
        }

        int full = Render(1), half = Render(.5f);
        if (half <= 0 || full <= half || Render(0) != 0 || Render(1, 1) != 0)
            throw new Exception("Contact shadows did not follow foot pressure and lift");
    }

    static void CheckCoatGradient()
    {
        // Exercise both implicit endpoints of a painted gradient, including
        // the guest ID check. A matching color outside this coat is unrelated.
        using var canvas = new VectorCanvas();
        using var frame = new Bitmap(220, 220, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        double[] stream = [
            1, 2, 60, 70, 3, 160, 70, 3, 160, 90, 3, 60, 90, 5,
            11, 60, 80, 160, 80, 3, .2, 0xffbcf787, .5, 0xff72c779, .8, 0xff37947c,
            0
        ];
        var frog = new Preferences { Pet = Species.Rabbit, Guest = true, Breed = "frog", Outline = false };
        int[] Swatch(Preferences options)
        {
            canvas.Paint(frame, stream, options, new(), 0);
            return [frame.GetPixel(66, 80).G, frame.GetPixel(110, 80).G, frame.GetPixel(154, 80).G];
        }
        var natural = Swatch(frog);
        var dyed = frog with { Coat = Coat.Midnight };
        var night = Swatch(dyed);
        if (night.Max() >= natural.Min() || night.Distinct().Count() != 3 ||
            !natural.SequenceEqual(Swatch(dyed with { Breed = "axolotl", Pet = Species.Octopus })))
            throw new Exception("Guest coat lost its gradient or recolored another animal");
    }

    static void CheckImpact(PetRenderer art, Preferences options, Pose pose, string label, Vector2 direction)
    {
        // Include a wide gap and an overhead target. Exercise the painted
        // paw and window placement together on a monitor left of the origin.
        const float scale = .56f;
        var body = new Vector2(-940, 525);
        var aim = direction * (56 * scale + 26);
        var pointer = body + aim;
        var target = aim / (2.36f * scale);
        pose = pose with { AimX = target.X, AimY = target.Y };
        art.Render(options, pose, scale);
        var frame = new FollowerFrame(body + (5 * direction + 40 * Vector2.UnitY) * scale, pose, 0);
        var point = CompanionView.Place(frame, pointer, new(-1920, 0, 1920, 1080), scale, art.Contact, art.Bounds);
        var contact = new Vector2(point.X, point.Y) + new Vector2(art.Contact.X, art.Contact.Y) * scale;
        if (Vector2.Distance(contact, pointer) > 5)
            throw new Exception($"{label} missed {pose.Action} at {direction} by {Vector2.Distance(contact, pointer):F1}px");
    }
}
