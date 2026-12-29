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
        CheckLip();

        using var still = Frame(161, 148);
        using var live = Frame(161, 148);
        using var front = Frame(161, 148);
        using var smallFront = Frame(104, 95);
        using var renderer = new PetRenderer();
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

            CottageArt.Front(front, pet);
            CottageArt.Front(smallFront, pet);
            CheckEdges(front, pet, 42);
            foreach (var companion in Roster.Companions.Where(c => c.Pet == pet))
            foreach (bool sculpted in new[] { false, true })
            foreach (bool anime in new[] { false, true })
            {
                var style = companion.Select(new() { Anime = anime, Sculpted = sculpted });
                CheckSeating(style, front, renderer, .56f);
                CheckSeating(style, smallFront, renderer, .36f);
            }
            byte[] preview = Pixels(still);
            CottageArt.Build(still, pet, 1, false, front);
            Check(preview.SequenceEqual(Pixels(still)), $"{pet} matches cached foreground");

            foreach (bool reduced in new[] { false, true })
            {
                CottageArt.Build(still, pet, 1, reduced);
                CottageArt.Occupy(live, still, 0, reduced);
                byte[] first = Pixels(live);
                CottageArt.Occupy(live, still, 1, reduced);
                Check(first.SequenceEqual(Pixels(live)) == reduced, $"{pet} animation and reduced motion");
                CheckEdges(live, pet, 41);
            }
            CheckDecor(pet, still, front, live);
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

    private static void CheckDecor(Species pet, Bitmap still, Bitmap front, Bitmap live)
    {
        var previews = new HashSet<string>();
        var arriving = CottageArt.Visit.From(.5f, new(Act.Walk), false);
        var settled = CottageArt.Visit.From(1, new(Act.Sit), false);
        var nodding = CottageArt.Visit.From(1, new Pose(Act.Sit) { Drowsiness = .5f }, false);
        var asleep = CottageArt.Visit.From(1, new(Act.Sleep), false);
        Check(nodding.Warmth < settled.Warmth && nodding.Warmth > asleep.Warmth,
            "Home light should dim gradually as the pet nods off");
        Check(asleep.Interval > settled.Interval && default(CottageArt.Visit).Interval > asleep.Interval,
            "Unoccupied and sleeping homes refresh less often");
        Check(CottageArt.Visit.From(.5f, new(Act.Walk), true) == default, "Reduced motion skips moving decor");
        foreach (var decor in Enum.GetValues<HomeDecor>())
        {
            using var preview = CottageArt.Preview(pet, decor, 80);
            Check(preview.Size == new Size(80, 73) && previews.Add(Convert.ToBase64String(Pixels(preview))),
                $"{pet} distinct {decor} studio preview");

            CottageArt.Front(front, pet, decor);
            CottageArt.Build(still, pet, 1, false, front, decor);
            CottageArt.Occupy(live, still, .7f, false);
            var empty = Pixels(live);
            CottageArt.Occupy(live, still, .7f, false, arriving);
            var threshold = Pixels(live);
            CheckEdges(live, pet, 43);
            Check(!empty.SequenceEqual(threshold), $"{pet} {decor} responds to entry");
            CottageArt.Occupy(live, still, .7f, false, settled);
            var seated = Pixels(live);
            CottageArt.Occupy(live, still, .7f, false, asleep);
            CheckEdges(live, pet, 44);
            Check(!seated.SequenceEqual(Pixels(live)), $"{pet} {decor} softens on sleep");
            CottageArt.Occupy(live, still, .7f, false, arriving);
            Check(threshold.SequenceEqual(Pixels(live)), $"{pet} {decor} reverses at threshold");
            CottageArt.Occupy(live, still, 0, true, asleep);
            var frozen = Pixels(live);
            CottageArt.Occupy(live, still, 8, true, asleep);
            Check(frozen.SequenceEqual(Pixels(live)), $"{pet} {decor} respects reduced motion");
        }
    }

    private static Bitmap Frame(int w, int h) => new(w, h, PixelFormat.Format32bppPArgb);

    private static void CheckLip()
    {
        using var front = Frame(3, 2);
        front.SetPixel(0, 0, Color.White);
        front.SetPixel(1, 0, Color.FromArgb(199, Color.White));
        front.SetPixel(2, 1, Color.FromArgb(200, Color.White));
        var location = new Point(-410, -98);
        var edge = new Point(-408, -97);
        var mask = new CottageLip(front);
        var lip = mask.At(location, 255);
        Check(!default(CottageLip).Contains(Point.Empty) && mask.At(location, 0) == default, "Hidden rim");
        Check(lip.Contains(location) && lip.Contains(edge), "Opaque furniture on negative monitor");
        Check(!lip.Contains(new(-409, -98)) && !lip.Contains(new(-410, -97)), "Soft edges and gaps");
        Check(!lip.Contains(new(-411, -98)) && !lip.Contains(new(-407, -98)) &&
            !lip.Contains(new(-410, -99)) && !lip.Contains(new(-410, -96)), "Rim bounds");
        var fading = mask.At(location, 200);
        Check(fading.Contains(location) && !fading.Contains(edge) && !mask.At(location, 199).Contains(location),
            "Rim opacity combines with furniture alpha");
        var moved = mask.At(Point.Empty, 255);
        Check(moved.Contains(Point.Empty) && !moved.Contains(location), "Rim follows the home");
        Check(lip == mask.At(location, 255) && lip != fading && lip != moved, "Hit mask refresh on fade or move");
        front.SetPixel(0, 0, Color.Transparent);
        var replaced = new CottageLip(front).At(location, 255);
        Check(lip != replaced && lip.Contains(location) && !replaced.Contains(location), "Independent rim snapshots");
    }

    private static void CheckSeating(Preferences options, Bitmap front, PetRenderer renderer, float scale)
    {
        var pet = options.Pet;
        // The rim must intersect the sleeper even at the minimum desktop size.
        var sleeper = renderer.Render(options with { Effects = false },
            new Pose(Act.Sleep, Time: 2, Progress: 1, Heading: .12f), scale * .92f, 1);
        int x0 = (int)MathF.Round((front.Width - sleeper.Width) * .5f);
        int y0 = (int)MathF.Round((244 - Outing.BedHeight(pet)) * scale - sleeper.Width * 145f / 220);
        var lip = new CottageLip(front);
        int occupied = 0, hidden = 0;
        for (int y = 0; y < sleeper.Height && y + y0 < front.Height; y++)
        for (int x = 0; x < sleeper.Width; x++)
        {
            if (sleeper.GetPixel(x, y).A < 191) continue;
            occupied++;
            var point = new Point(x + x0, y + y0);
            bool blocked = lip.Contains(point);
            if (blocked != (front.GetPixel(point.X, point.Y).A >= 200))
                throw new InvalidOperationException($"{pet} hit mask differs from rim at {point}");
            if (blocked) hidden++;
        }
        Check(hidden > 0 && hidden < occupied * .45f, $"{Roster.Current(options).Id} tucked behind home rim ({hidden}/{occupied}, sculpted {options.Sculpted}, anime {options.Anime}, scale {scale})");

        using var output = Frame(front.Width, front.Height);
        var bounds = new RectangleF(PointF.Empty, output.Size);
        foreach (float depth in new[] { 0f, .4f, 1f })
        {
            using (var g = Graphics.FromImage(output))
            {
                g.Clear(Color.Transparent);
                CottageArt.ComposeFront(g, front, bounds, depth);
            }
            int alpha = output.GetPixel(front.Width / 2, (int)MathF.Round(241 * scale)).A;
            Check(Math.Abs(alpha - CottageArt.Occlusion(depth)) <= 1, $"{pet} entry at {depth}");
        }
        Check(CottageArt.Occlusion(0) == 0 && CottageArt.Occlusion(.4f) is > 0 and < 255 &&
            CottageArt.Occlusion(1) == 255, "Entry crosses the threshold");
    }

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
