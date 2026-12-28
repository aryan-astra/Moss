using Moss.Core;
using Moss.Windows;

internal static class ShadowChecks
{
    public static void Run()
    {
        CheckStride();
        using var renderer = new PetRenderer();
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
                    if (alpha > 64 || y > 162 && alpha > 0 || falling && alpha > previous + 1)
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
            // fainter ellipse on the original floor, clear of the tucked feet.
            var jump = new Pose(Act.Jump, Progress: .4f, Heading: yaw, Lift: .5f);
            image = renderer.Render(options, jump, 1);
            int row = 147 + (int)(Choreography.JumpHeight * .5f);
            if (image.GetPixel(110, row).A is < 8 or > 20 || image.GetPixel(137, row).A < 3 ||
                image.GetPixel(110, row + 12).A != 0)
                throw new Exception($"Jump lost its ground shadow or fade for {label}");
        }
    }

    static void CheckStride()
    {
        // On a gallop, one supporting paw can be a full stride ahead of
        // the next. A change of support must not pull the shadow along.
        foreach (var pose in new[] { new Pose(Act.Run, Speed: 320), new Pose(Act.Idle, TravelWeight: 1) })
        {
            var shadow = new GroundShadow();
            shadow.Plant(new(143, 154), 1);
            shadow.SetMotion(pose);
            var ellipse = shadow.Ellipse(1, 44, 0);
            if (ellipse.X != 110 || ellipse.Y != 147)
                throw new Exception($"A moving paw displaced the floor shadow for {pose}");
        }
    }
}
