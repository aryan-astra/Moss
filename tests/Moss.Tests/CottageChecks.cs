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

        using var still = Frame(288, 264);
        using var live = Frame(288, 264);
        int previous = 0;
        foreach (float progress in new[] { .08f, .21f, .38f, .55f, .8f, 1f })
        {
            CottageArt.Build(still, Species.Cat, progress, true);
            int coverage = 0;
            for (int y = 0; y < still.Height; y += 4)
                for (int x = 0; x < still.Width; x += 4)
                    if (still.GetPixel(x, y).A > 200) coverage++;
            Check(coverage > previous, "Construction stage " + progress);
            previous = coverage;
        }
        Check(still.GetPixel(144, 189).GetBrightness() < .4f, "Recessed doorway");
        Check(still.GetPixel(77, 198).GetBrightness() > .6f, "Window light");
        foreach (bool reduced in new[] { false, true })
        {
            CottageArt.Occupy(live, still, 0, reduced);
            byte[] first = Pixels(live);
            CottageArt.Occupy(live, still, 1, reduced);
            Check(first.SequenceEqual(Pixels(live)) == reduced, "Reduced motion and ambient animation");
        }

        // Track the silhouette while parts are in flight at the default pet size.
        using var smallHouse = Frame(161, 148);
        using var occupied = Frame(161, 148);
        for (int i = 0; i <= 200; i++)
        {
            CottageArt.Build(smallHouse, Species.Cat, i / 200f, false);
            CheckEdges(smallHouse);
        }
        var roofs = new HashSet<int>();
        foreach (var pet in Enum.GetValues<Species>())
        {
            CottageArt.Build(smallHouse, pet, 1, false);
            CottageArt.Occupy(occupied, smallHouse, (int)pet * .25f, false);
            CheckEdges(occupied);
            Check(roofs.Add(occupied.GetPixel(85, 30).ToArgb()), "Distinct roof for " + pet);
        }
    }

    private static Bitmap Frame(int w, int h) => new(w, h, PixelFormat.Format32bppPArgb);

    private static void CheckEdges(Bitmap frame)
    {
        for (int x = 0; x < frame.Width; x++)
            Check(frame.GetPixel(x, 0).A + frame.GetPixel(x, frame.Height - 1).A == 0, "Vertical clipping");
        for (int y = 0; y < frame.Height; y++)
            Check(frame.GetPixel(0, y).A + frame.GetPixel(frame.Width - 1, y).A == 0, "Horizontal clipping");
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
