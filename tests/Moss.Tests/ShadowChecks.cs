using Moss.Core;
using Moss.Windows;

internal static class ShadowChecks
{
    static int MaxGroundAlpha(Species pet) => pet is Species.Cat or Species.BlackCat ? 148 : 105;

    public static void Run()
    {
        CheckStride();
        using var renderer = new PetRenderer();
        CheckRoster(renderer);
        foreach (bool sculpted in new[] { false, true })
        foreach (var pet in new[] { Species.Bean, Species.Cat })
        foreach (int degrees in new[] { 7, 34, -34, 90 })
        {
            var options = new Preferences { Pet = pet, Sculpted = sculpted, Outline = false, Effects = false };
            float yaw = degrees * MathF.PI / 180;
            var stand = new Pose(Act.Drag, Time: 1.2f, Progress: 1, Heading: yaw,
                AimX: pet == Species.Bean ? 0 : 14, AimY: -42);
            var image = renderer.Render(options, stand, 1);
            string label = $"{pet}, {degrees} degrees, sculpted={sculpted}";
            if (renderer.LiveFrame == sculpted) throw new Exception($"Unexpected renderer for {label}");

            // Below the silhouette each row should have one soft peak. A
            // rotated shadow sends its center sideways as the rows descend.
            var pixels = PortraitChecks.Copy(image);
            int first = (int)MathF.Ceiling(renderer.Bounds.Bottom);
            int center = -1;
            for (int y = first; y < 180; y++)
            {
                int left = image.Width, right = -1, previous = 0;
                bool falling = false;
                for (int x = 0; x < image.Width; x++)
                {
                    int alpha = pixels[y * image.Width + x] >>> 24;
                    if (alpha > MaxGroundAlpha(pet) || y > Math.Max(first, 147) + 16 && alpha > 0 || falling && alpha > previous + 1)
                        throw new Exception($"Heavy or doubled ground shadow at ({x}, {y}) for {label}");
                    falling |= alpha < previous;
                    previous = alpha;
                    if (alpha < 3) continue;
                    left = Math.Min(left, x);
                    right = x;
                }
                if (right - left < 16) continue;
                int mid = (left + right) / 2;
                if (center >= 0 && Math.Abs(mid - center) > 2)
                    throw new Exception($"Diagonal ground shadow for {label}");
                center = mid;
            }
            if (center < 0) throw new Exception($"Missing ground contact for {label}");

            // The window has moved up half the jump height. Look for the
            // fainter cast on the original floor, clear of the tucked feet.
            var jump = new Pose(Act.Jump, Progress: .4f, Heading: yaw, Lift: .5f);
            image = renderer.Render(options, jump, 1);
            int row = 147 + (int)(Choreography.JumpHeight * .5f);
            var midair = Row(image, row);
            if (midair.Peak is < 11 or > 20 || image.GetPixel(110, row).A < 8 || image.GetPixel(137, row).A < 3 ||
                image.GetPixel(110, row + 22).A != 0)
                throw new Exception($"Jump lost its ground shadow or fade for {label}: {midair}");
        }
    }

    static void CheckRoster(PetRenderer renderer)
    {
        foreach (bool sculpted in new[] { false, true })
        foreach (bool anime in new[] { false, true })
        foreach (var pet in Roster.Companions)
        {
            var options = pet.Select(new Preferences
            {
                Sculpted = sculpted, Anime = anime, Outline = false, Effects = false
            });
            string label = $"{pet.Id}, sculpted={sculpted}, anime={anime}";
            // Sample completely below the unoutlined art. The dark center
            // must give way to a broad translucent edge even on small pets.
            var idle = renderer.Render(options, new(), 1);
            if (renderer.LiveFrame == sculpted) throw new Exception($"Unexpected renderer for {label}");
            int first = (int)MathF.Ceiling(renderer.Bounds.Bottom);
            var rest = Row(idle, first);
            bool cat = options.Pet is Species.Cat or Species.BlackCat;
            if (rest.Peak < (cat ? 115 : 80) || rest.Peak > MaxGroundAlpha(options.Pet) || rest.Width < 60 || rest.Center <= 110)
                throw new Exception($"Missing soft rightward cast at rest for {label}: {rest}");

            var grip = new Pose(Act.Drag, Time: .7f, Progress: 1, Heading: 1.4f, AimX: 23, AimY: 2);
            var reach = renderer.Render(options, grip, 1);
            var drag = Row(reach, (int)MathF.Ceiling(renderer.Bounds.Bottom));
            if (drag.Peak < (cat ? 105 : 75) || drag.Peak > MaxGroundAlpha(options.Pet) || drag.Width < 70 ||
                pet.Id == "snorlax" && (drag.Width < rest.Width + 12 || drag.Center <= rest.Center + 3))
                throw new Exception($"Lost the body or extended grip for {label}: {drag}, rest {rest}");

            // In a moving three-quarter grip the near foot can project
            // well past the root. It should still be grounded at small DPI.
            var moving = Choreography.Preview(Act.Drag, .43f * Choreography.Duration(Act.Drag), -.75f);
            var front = renderer.Render(options, moving, .56f);
            int firstFree = (int)MathF.Ceiling(renderer.Bounds.Bottom * front.Width / 220);
            var near = Row(front, Math.Max(firstFree, (int)(147f * front.Width / 220)));
            if (near.Width < 12 || near.Peak < 3)
                throw new Exception($"Moving grip reached beyond the shadow for {label}: {near}");

            var leap = new Pose(Act.Jump, Progress: .5f, Lift: 1);
            var high = renderer.Render(options, leap, 1);
            int floor = (int)(147 + Choreography.JumpHeight);
            var apex = Row(high, floor);
            if (apex.Peak is < 5 or > 10 || apex.Width < 60 || Row(high, floor - 22).Peak != 0)
                throw new Exception($"Floating or missing jump shadow for {label}: {apex}");

            // At desktop size, check the contact just below bare feet and
            // the broader cast beyond the white sticker's own shading.
            var bare = renderer.Render(options, new(), .56f);
            int contactRow = (int)MathF.Ceiling(renderer.Bounds.Bottom * bare.Width / 220);
            int contact = cat ? DarkenedPixels(bare, contactRow, 7, 92, background: 24)
                : DarkenedPixels(bare, contactRow, dark: 11, light: 65);
            if (contact < 8)
                throw new Exception($"Weak desktop contact for {label}: {contact} visible pixels");

            var small = renderer.Render(options with { Outline = true }, new(), .56f);
            int row = (int)MathF.Ceiling((renderer.Bounds.Bottom + 7) * small.Width / 220);
            var sticker = Row(small, row);
            int cast = cat ? DarkenedPixels(small, row, 2, 24, background: 24)
                : DarkenedPixels(small, row, dark: 2, light: 10);
            if (sticker.Width < 16 || cast < 12)
                throw new Exception($"Weak cast beyond the sticker for {label}: {cast} visible pixels, {sticker}");
        }
    }

    static int DarkenedPixels(Bitmap image, int y, int dark, int light, int background = 48)
    {
        // Composite over two gray wallpapers. Alpha alone can pass even
        // when the shadow color nearly matches a dark desktop.
        int count = 0;
        for (int x = 0; x < image.Width; x++)
        {
            Color pixel = image.GetPixel(x, y);
            float luma = .2126f * pixel.R + .7152f * pixel.G + .0722f * pixel.B;
            float alpha = pixel.A / 255f;
            if ((background - luma) * alpha >= dark && (240 - luma) * alpha >= light) count++;
        }
        return count;
    }

    static (int Peak, int Width, float Center) Row(Bitmap image, int y)
    {
        int peak = 0, width = 0, mass = 0, moment = 0;
        for (int x = 0; x < image.Width; x++)
        {
            int alpha = image.GetPixel(x, y).A;
            if (alpha == 0) continue;
            if (x == 0 || x == image.Width - 1)
                throw new Exception($"Clipped shadow at ({x}, {y})");
            if (alpha >= 2) width++;
            peak = Math.Max(peak, alpha);
            mass += alpha;
            moment += alpha * x;
        }
        return (peak, width, moment / Math.Max(1f, mass) + .5f);
    }

    static void CheckStride()
    {
        // On a gallop, one supporting paw can be a full stride ahead of
        // the next. A change of support must not pull the shadow along.
        var pixels = new uint[220 * 220];
        var body = new Rectangle(70, 88, 80, 64);
        for (int y = body.Top; y < body.Bottom; y++)
            pixels.AsSpan(y * 220 + body.Left, body.Width).Fill(0xffffffff);
        foreach (var pose in new[] { new Pose(Act.Run, Speed: 320), new Pose(Act.Idle, TravelWeight: 1) })
        {
            var shadow = new GroundShadow();
            shadow.Plant(new(143, 154), 1);
            shadow.SetMotion(pose);
            var footprint = shadow.Project(pixels, 0u, 220, body, 0);
            if (footprint.X != 110 || footprint.Y != 150)
                throw new Exception($"A moving paw displaced the floor shadow for {pose}");
        }
    }
}
