using Moss.Core;
using Moss.Windows;
using static System.MathF;

public static class HeadphoneChecks
{
    public static void Run()
    {
        CheckVectorProfile();
        CheckScaleChanges();
        using var renderer = new PetRenderer();
        CheckCatchTurn(renderer);
        CheckCatFit(renderer);
        foreach (var pet in Enum.GetValues<Species>())
        {
            var options = new Preferences { Sculpted = true, Pet = pet, Effects = false };
            var still = new Pose(Heading: .72f);
            int clean = Fingerprint(renderer.Render(options, still, .56f));
            var paw = renderer.Contact;
            int worn = Fingerprint(renderer.Render(options, still with { Listening = true }, .56f));
            if (clean == worn || paw != renderer.Contact)
                throw new Exception($"Missing headphones or shifted paw for {pet}");
            if (Fingerprint(renderer.Render(options, still, .56f)) != clean ||
                !renderer.Headphones.IsEmpty || renderer.Headset != null)
                throw new Exception($"Stale headphones for {pet}");

            for (int i = 0; i < 8; i++)
            {
                var pose = new Pose(Heading: i * Tau / 8, Time: .85f, Listening: true, Beat: .72f);
                CheckTarget(renderer, options, pose, .56f);
            }
            foreach (var act in new[] { Act.Run, Act.Left, Act.Drag, Act.Pounce, Act.Roll, Act.Dance })
            {
                var pose = Choreography.Preview(act, Choreography.Duration(act) * .43f, -1.14f);
                CheckTarget(renderer, options, pose with { Listening = true, Beat = 1 }, .56f);
            }
            CheckTarget(renderer, options, still with { Listening = true }, 1.75f);
            MaskChecks(renderer, options);
        }

        // A fixed side view isolates the illuminated meters from head motion.
        var prefs = new Preferences { Sculpted = true, Effects = false };
        var profile = new Pose(Act.Wave, Heading: PI / 2, Listening: true);
        int quiet = Fingerprint(renderer.Render(prefs, profile, 1.75f));
        if (Fingerprint(renderer.Render(prefs, profile with { Beat = 1 }, 1.75f)) == quiet)
            throw new Exception("Headphone meters ignored the beat");
        prefs = prefs with { ReducedMotion = true };
        if (Fingerprint(renderer.Render(prefs, profile, 1.75f)) !=
            Fingerprint(renderer.Render(prefs, profile with { Beat = 1 }, 1.75f)))
            throw new Exception("Headphone meters moved with reduced motion enabled");
    }

    static void CheckCatchTurn(PetRenderer renderer)
    {
        // During an overhead catch the dog and bear look toward the viewer
        // even in profile. The next cat frame must use its own heading.
        var catchPose = new Pose(Act.Drag, Progress: 1, Heading: PI / 2,
            Listening: true, AimX: 14, AimY: -42);
        foreach (var pet in new[] { Species.Dog, Species.Bear, Species.Cat })
        {
            renderer.Render(new() { Pet = pet, Sculpted = false, Effects = false }, catchPose, 1);
            bool bothCups = renderer.Headphones.Width > renderer.HeadBounds.Width;
            if (!renderer.LiveFrame || renderer.Headset == null || bothCups != (pet != Species.Cat))
                throw new Exception($"Illustrated headset did not follow the face of {pet} during a catch");
        }
    }

    static void CheckCatFit(PetRenderer renderer)
    {
        // The same cat has a smaller skull in the soft style. Neither
        // headset should float above the crown or cover the turned face.
        foreach (bool anime in new[] { false, true })
        foreach (int angle in new[] { 0, 180, 29, -34 })
        {
            var options = new Preferences { Pet = Species.Cat, Sculpted = true, Anime = anime, Effects = false };
            var pose = angle is 0 or 180 ? new Pose(ReducedMotion: true)
                : new Pose(Act.Drag, Progress: 1, AimX: CopySign(14, angle), AimY: -42);
            renderer.Render(options, pose with { Heading = angle * PI / 180, Listening = true }, 2);
            var band = Pixels(renderer.Headphones, 2);
            var head = Pixels(renderer.HeadBounds, 2);
            if (renderer.Headset is not { } mask || band.Width > head.Width * 1.5f)
                throw new Exception($"Incorrect cat headset width at {angle} degrees (anime={anime})");
            int x = head.Left + head.Width / 2, y = head.Top + head.Height / 2;
            for (int dx = -head.Width / 6; dx <= head.Width / 6; dx++)
                if (mask.HitTest(band, new(x + dx, y)))
                    throw new Exception($"Headphones covered the cat's face at {angle} degrees");
            if (angle == 180)
            {
                // The back view exposes any daylight under the headband.
                int rim = head.Top;
                while (rim >= band.Top && !mask.HitTest(band, new(x, rim))) rim--;
                if (head.Top - rim > 2)
                    throw new Exception("Cat headband lifted away from the crown");
            }
        }
    }

    static void CheckVectorProfile()
    {
        using var phones = new VectorHeadphones();
        var mask = new HeadsetMask();
        foreach (int size in new[] { 64, 123, 264 })
        {
            using var frame = new Bitmap(size, size);
            // Pass through both profiles, including a shrinking far arc that
            // previously triggered a native GDI+ error between exact poses.
            foreach (int direction in new[] { -1, 1 })
            {
                for (int i = -8; i <= 8; i++)
                {
                    var pose = new Pose(Heading: direction * (PI / 2 + .01f * i), Listening: true);
                    var area = phones.Draw(frame, new(110, 90), new(86, 69, 48, 42), pose, mask);
                    if (area.IsEmpty) throw new Exception("Headphones disappeared while turning sideways");
                }
                // At a three-quarter turn the far cheek is already clear.
                var turn = new Pose(Heading: direction * 29 * PI / 180, Listening: true);
                var band = phones.Draw(frame, new(110, 90), new(86, 69, 48, 42), turn, mask);
                var target = Pixels(band, size / 220f);
                for (int y = (int)Ceiling(90 * size / 220f); y < target.Bottom; y++)
                    for (int x = size / 2; x >= target.Left && x < target.Right; x += direction)
                        if (mask.HitTest(target, new(x, y)))
                            throw new Exception("The far cup left a clickable sliver on the cheek");
            }
        }
    }

    static void CheckScaleChanges()
    {
        var options = new Preferences { Pet = Species.BlackCat, Sculpted = true, Effects = false, Outline = true };
        var pose = new Pose(Heading: .4f, Listening: true, Beat: .87f);
        // Cross the 264 px supersampling boundary in both directions.
        float[] scales = [1.2f, .56f, 1.21f];
        var expected = scales.Select(scale =>
        {
            using var fresh = new PetRenderer();
            return Fingerprint(fresh.Render(options, pose, scale));
        }).ToArray();
        using var renderer = new PetRenderer();
        foreach (var scale in scales) renderer.Render(options, pose, scale);
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int round = 0; round < 3; round++)
            for (int i = 0; i < scales.Length; i++)
                if (Fingerprint(renderer.Render(options, pose, scales[i])) != expected[i])
                    throw new Exception("A previous scale left stale pixels on the listening pet");
        if (GC.GetAllocatedBytesForCurrentThread() - start >= 85_000)
            throw new Exception("Changing headset scale reallocated large raster buffers after warm-up");
    }

    static void MaskChecks(PetRenderer renderer, Preferences options)
    {
        var front = new Pose(Listening: true, ReducedMotion: true);
        var frame = renderer.Render(options, front, .56f);
        var cranium = renderer.HeadBounds;
        float scale = frame.Width / 220f;
        Rectangle target = Pixels(renderer.Headphones, scale);
        var face = new Point((int)(renderer.Head.X * scale), (int)(renderer.Head.Y * scale));
        var saved = new HeadsetMask();
        saved.CopyFrom(renderer.Headset);
        if (!target.Contains(face) || saved.HitTest(target, face))
            throw new Exception($"The band blocked patting {options.Pet}");

        var enlarged = new Rectangle(-243, -95, target.Width * 2, target.Height * 2);
        var hits = new List<Point>();
        for (int y = 0; y < target.Height; y++)
            for (int x = 0; x < target.Width; x++)
            {
                var pixel = new Point(target.X + x, target.Y + y);
                bool hit = saved.HitTest(target, pixel);
                if (hit) hits.Add(pixel);
                if (hit != saved.HitTest(enlarged, new(enlarged.X + 2 * x + 1, enlarged.Y + 2 * y)))
                    throw new Exception($"Scaled headphone mask shifted for {options.Pet}");
            }
        if (hits.Count == 0 || saved.HitTest(target, new(target.Right, target.Bottom)))
            throw new Exception($"Empty or unbounded headphone mask for {options.Pet}");

        foreach (float yaw in new[] { -PI / 2, PI / 2 })
        {
            // At this resolution the unlit meter marks have their exact
            // material color. They sit over the cheek in a profile view.
            frame = renderer.Render(options, front with { Heading = yaw }, 1.62f);
            if (renderer.HeadBounds.Width >= cranium.Width)
                throw new Exception($"Profile kept the full face width for {options.Pet}");
            var region = Pixels(renderer.Headphones, frame.Width / 220f);
            int meters = 0;
            for (int y = region.Top; y < region.Bottom; y++)
                for (int x = region.Left; x < region.Right; x++)
                {
                    if ((frame.GetPixel(x, y).ToArgb() & 0xffffff) != 0x81e7c7) continue;
                    meters++;
                    if (renderer.Headset?.HitTest(region, new(x, y)) != true)
                        throw new Exception($"Visible earcup missed for {options.Pet} facing {yaw}");
                }
            if (meters == 0) throw new Exception($"Missing profile meters for {options.Pet}");
        }

        // The UI can still be displaying the old pose while the renderer
        // has already reused its mask buffer for another orientation.
        if (hits.Any(point => !saved.HitTest(target, point)))
            throw new Exception($"Borrowed mask changed the displayed frame for {options.Pet}");
        saved.CopyFrom(null);
        if (saved.HitTest(target, hits[0])) throw new Exception("Hidden headset retained a hit area");

        // Removing the accessory must leave the same projected head. The
        // compressible bodies, however, spread when settling down to sleep.
        renderer.Render(options, front with { Listening = false }, 1.12f);
        if (renderer.HeadBounds != cranium)
            throw new Exception($"Scale or headphones altered the head for {options.Pet}");
        if (options.Pet is Species.Bean or Species.Octopus)
        {
            renderer.Render(options, new Pose(Act.Sleep, Progress: 1), .56f, inside: 1);
            if (renderer.HeadBounds.Height >= cranium.Height)
                throw new Exception($"Resting head did not compress for {options.Pet}");
        }
    }

    static Rectangle Pixels(RectangleF box, float scale) => Rectangle.FromLTRB(
        (int)Round(box.Left * scale), (int)Round(box.Top * scale),
        (int)Round(box.Right * scale), (int)Round(box.Bottom * scale));

    internal static void CheckTarget(PetRenderer renderer, Preferences options, Pose pose, float scale)
    {
        renderer.Render(options, pose, scale);
        var hit = renderer.Headphones;
        var body = RectangleF.Inflate(renderer.Bounds, 2, 2);
        var head = renderer.HeadBounds;
        if (head.IsEmpty || !body.Contains(head) ||
            Abs(head.Left + head.Width / 2 - renderer.Head.X) > .001f ||
            Abs(head.Top + head.Height / 2 - renderer.Head.Y) > .001f)
            throw new Exception($"Head projection drifted for {options.Pet} during {pose.Action}");
        if (!body.Contains(hit) || hit.Width < 8 || hit.Height < 8 ||
            hit.Left < 4 || hit.Top < 4 || hit.Right > 216 || hit.Bottom > 216)
            throw new Exception($"Headphone target for {options.Pet} during {pose.Action} at {scale}x: {hit}");
    }

    static int Fingerprint(Bitmap frame)
    {
        int hash = 0;
        for (int y = 0; y < frame.Height; y += 3)
            for (int x = 0; x < frame.Width; x += 3)
                hash = unchecked(hash * 31 + frame.GetPixel(x, y).ToArgb());
        return hash;
    }
}
