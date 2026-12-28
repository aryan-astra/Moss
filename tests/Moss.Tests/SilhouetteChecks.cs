using System.Drawing.Imaging;
using Moss.Core;
using Moss.Windows;
using static PortraitChecks;

internal static class SilhouetteChecks
{
    public static void Run()
    {
        CheckUnion();
        using var art = new PetRenderer();
        foreach (bool anime in new[] { false, true })
        {
            var cat = new Preferences { Pet = Species.Cat, Anime = anime, Effects = false, Outline = false };
            int[] Draw(Preferences options, Pose pose)
            {
                var pixels = Copy(art.Render(options, pose, 1.5f));
                if (!art.LiveFrame) throw new Exception($"No illustrated frame. {LiveArt.Failure}");
                return pixels;
            }

            // Snorlax uses the same plum pen for anatomy and facial marks.
            // With the face turned away there should be no plum lines left.
            const int plum = unchecked((int)0xff452638);
            var front = Draw(cat, new());
            if (!front.Contains(plum) || !front.Contains(unchecked((int)0xfffb7889)))
                throw new Exception($"Lost the tabby's expression or nose (anime={anime})");
            foreach (bool outline in new[] { false, true })
            {
                var rear = Draw(cat with { Outline = outline }, new(Heading: MathF.PI));
                if (rear.Contains(plum))
                    throw new Exception($"Tabby has interior body contours (anime={anime}, outline={outline})");
            }

            // Pipkin's pink tail is a pair of superimposed strokes. Dropping
            // both along with the contour would remove the entire tail.
            var mouse = Draw(cat with { Pet = Species.Mouse }, new(Heading: MathF.PI / 2));
            if (!mouse.Contains(unchecked((int)0xffffaca0)))
                throw new Exception($"Lost the mouse's tail (anime={anime})");
        }
    }

    static void CheckUnion()
    {
        using var canvas = new VectorCanvas();
        using var image = new Bitmap(440, 440, PixelFormat.Format32bppPArgb);
        // Two intersecting pieces and a narrow, stroke-only extension.
        double[] stream = [
            1, 2, 60, 60, 3, 120, 60, 3, 120, 120, 3, 60, 120, 5, 6, 0xffffac54,
            1, 2, 98, 75, 3, 150, 75, 3, 150, 105, 3, 98, 105, 5, 6, 0xffffac54,
            1, 2, 130, 90, 3, 170, 90, 7, 0xffffac54, 4, 0
        ];
        // Lift the drawing clear of the ground shadow.
        canvas.Paint(image, stream, new() { Outline = false }, new(Lift: 1), 0);
        var bounds = canvas.Bounds;
        if (image.GetPixel(117, 180).A != 0 || image.GetPixel(342, 180).A != 255)
            throw new Exception("Unexpected border or missing stroke with the outline disabled");
        // GDI+ can round a channel up by one where the antialiased round cap
        // overlaps the fill. Compare the two rasters at each opaque pixel.
        const int left = 123, right = 340;
        Span<int> interior = stackalloc int[right - left];
        for (int x = left; x < right; x++)
        {
            var pixel = image.GetPixel(x, 180);
            if (pixel.A != 255) throw new Exception($"Gap in the unoutlined body at x={x}");
            interior[x - left] = pixel.ToArgb();
        }
        canvas.Paint(image, stream, new() { Outline = true }, new(Lift: 1), 0);
        if (bounds != canvas.Bounds) throw new Exception("The sticker changed the hit target");
        for (int x = left; x < right; x++)
            if (image.GetPixel(x, 180).ToArgb() != interior[x - left])
                throw new Exception($"The outline crossed the body at x={x}");
        foreach (int x in new[] { 117, 346 })
        {
            var rim = image.GetPixel(x, 180);
            if (rim.A != 255 || rim.B < 240)
                throw new Exception($"Missing outer sticker at x={x}");
        }
    }
}
