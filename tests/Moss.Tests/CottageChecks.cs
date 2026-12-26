using System.Drawing.Imaging;
using Moss.Core;
using Moss.Windows;

public static class CottageChecks
{
    public static void Run()
    {
        var monitor = new Rectangle(-1920, -900, 1920, 1080);
        var door = new PointF(-300, 120);
        var house = Cottage.Placement(door, monitor, 1);
        Check(house == new Rectangle(-444, -124, 288, 264), "Doorstep alignment");
        Check(monitor.Contains(Cottage.Placement(new PointF(-2000, 180), monitor, 1.6f)), "Bottom corner");
        var small = new Rectangle(0, 0, 180, 140);
        Check(small.Contains(Cottage.Placement(PointF.Empty, small, 2)), "Small work area");
        Check(Cottage.Placement(door, monitor, float.NaN).IsEmpty, "Invalid scale");

        using var still = Frame(161, 148);
        using var live = Frame(161, 148);
        var designs = new HashSet<string>();
        foreach (var pet in Enum.GetValues<Species>())
        {
            var stages = new HashSet<string>();
            for (int i = 0; i <= 40; i++)
            {
                CottageArt.Build(still, pet, i / 40f, false);
                CheckEdges(still, pet, i);
                if (i % 4 == 0) stages.Add(Silhouette(still));
            }
            Check(stages.Count >= 5, $"{pet} independent assembly stages");
            Check(designs.Add(Silhouette(still)), $"{pet} distinct home silhouette");
            Check(still.GetPixel(80, 131).A > 200, $"{pet} has a resting surface at the origin");

            foreach (bool reduced in new[] { false, true })
            {
                CottageArt.Build(still, pet, 1, reduced);
                CottageArt.Occupy(live, still, 0, reduced);
                byte[] first = Pixels(live);
                CottageArt.Occupy(live, still, 1, reduced);
                Check(first.SequenceEqual(Pixels(live)) == reduced, $"{pet} animation and reduced motion");
                CheckEdges(live, pet, 41);
            }
        }

        // Preparing another preview must not change the original home's animation.
        using var second = Frame(161, 148);
        CottageArt.Build(still, Species.Cat, 1, false);
        CottageArt.Occupy(live, still, .5f, false);
        byte[] cushion = Pixels(live);
        CottageArt.Build(second, Species.Dog, 1, false);
        CottageArt.Occupy(live, still, .5f, false);
        Check(cushion.SequenceEqual(Pixels(live)), "Independent cached homes");
    }

    private static Bitmap Frame(int w, int h) => new(w, h, PixelFormat.Format32bppPArgb);

    private static string Silhouette(Bitmap frame)
    {
        var mask = new System.Text.StringBuilder();
        for (int y = 2; y < frame.Height; y += 4)
            for (int x = 2; x < frame.Width; x += 4)
                mask.Append(frame.GetPixel(x, y).A > 180 ? '#' : '.');
        return mask.ToString();
    }

    private static void CheckEdges(Bitmap frame, Species pet, int stage)
    {
        for (int x = 0; x < frame.Width; x++)
            if (frame.GetPixel(x, 0).A + frame.GetPixel(x, frame.Height - 1).A != 0)
                throw new InvalidOperationException($"{pet} vertical clipping at stage {stage}, x={x}");
        for (int y = 0; y < frame.Height; y++)
            if (frame.GetPixel(0, y).A + frame.GetPixel(frame.Width - 1, y).A != 0)
                throw new InvalidOperationException($"{pet} horizontal clipping at stage {stage}, y={y}");
    }

    private static byte[] Pixels(Bitmap frame)
    {
        using var bytes = new MemoryStream();
        frame.Save(bytes, ImageFormat.Png);
        return bytes.ToArray();
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("Cottage check failed: " + message);
    }
}
