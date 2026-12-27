using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;
using static System.FormattableString;

// Off-screen replay of the desktop input, rendering and placement path.
// Every moving tick is painted and measured. The PNG samples eight per row.
internal static class PathQa
{
    const int Cell = 148, Margin = 122, Header = 60;
    const int Press = 264, Release = Press + 36, Last = Release + 24;
    static readonly Rectangle Work = new(0, 0, 1280, 900);
    static readonly (string Title, int[] Ticks)[] Rows =
    [
        ("Up", [0, 5, 10, 15, 20, 25, 30, 40]),
        ("Down", [41, 46, 51, 56, 61, 66, 71, 80]),
        ("Reverse", [85, 90, 95, 100, 105, 110, 115, 120]),
        ("Circle 1/2", [125, 130, 135, 140, 145, 150, 155, 160]),
        ("Circle 2/2", [165, 170, 175, 180, 185, 190, 195, 200]),
        ("Diagonal", [205, 210, 215, 220, 225, 230, 235, 240]),
        ("Press", [263, 264, 268, 273, 277, 278, 282, 286]),
        ("Release", [290, 296, 299, 300, 304, 308, 314, 324])
    ];

    static PointerSample Input(int tick)
    {
        Vector2 point = new(620, 660);
        if (tick <= 80) point.Y -= 6 * Math.Min(tick, 80 - tick);
        else if (tick <= 120) point.X += 8 * Math.Min(tick - 80, 120 - tick);
        else if (tick <= 200)
        {
            float angle = MathF.Tau * (tick - 120) / 80;
            point += new Vector2(-MathF.Sin(angle), MathF.Cos(angle) - 1) * 88;
        }
        else if (tick <= 240) point += new Vector2(-5, -5) * Math.Min(tick - 200, 240 - tick);
        else point += new Vector2(2, -2) * Math.Clamp(tick - (Press + 22), 0, 13);
        return new(new(MathF.Round(point.X), MathF.Round(point.Y)),
            tick >= Press && tick < Release ? Buttons.Left : Buttons.None);
    }

    internal static void Run(string folder, string? filter = null)
    {
        var ids = filter?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (ids?.Remove("cat") == true) ids.Add(Roster.Current(new()).Id);
        var cast = Roster.Companions.Where(p => ids == null || ids.Contains(p.Id)).ToArray();
        if (cast.Length == 0 || ids != null && ids.Count != cast.Length)
            throw new ArgumentException($"Unknown or empty companion selection '{filter}'", nameof(filter));

        Directory.CreateDirectory(folder);
        using var report = File.CreateText(Path.Combine(folder, "paths.csv"));
        report.WriteLine("id,style,frames,flightFrames,wallFrames,opaqueEdgeFrames,softEdgeFrames,maxBodyStepPx,bodyTick,maxHeadStepPx,headTick,maxAreaChangePct,areaTick,gripErrorPx,issues");
        using var title = new Font("Segoe UI", 12, FontStyle.Bold);
        using var label = new Font("Segoe UI", 9);
        int flagged = 0;
        foreach (var pet in cast)
        foreach (bool sculpted in new[] { false, true })
        {
            var settings = pet.Select(new() { Sculpted = sculpted, Effects = false, Outline = false });
            string style = sculpted ? "3d" : "illustrated";
            using var sheet = new Bitmap(Margin + Cell * 8, Header + Cell * Rows.Length);
            using var g = Graphics.FromImage(sheet);
            g.Clear(Color.FromArgb(238, 240, 242));
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.DrawString($"{pet.Name}   /   {style}   /   60 Hz   /   {settings.Size}%", title, Brushes.Black, 12, 6);
            g.DrawString("Tick · action or flight · heading in degrees      Pink ring = pointer     Pink dot = pointer beyond cell     Red border = review", label, Brushes.DimGray, 12, 30);
            for (int row = 0; row < Rows.Length; row++)
            {
                int y = Header + row * Cell;
                if (row % 2 == 0) g.FillRectangle(Brushes.WhiteSmoke, 0, y, sheet.Width, Cell);
                g.DrawString(Rows[row].Title, title, Brushes.Black, 12, y + Cell / 2 - 10);
            }
            string issues = Replay(settings, pet.Id, style, g, label, report);
            sheet.Save(Path.Combine(folder, $"{pet.Id}-{style}.png"), ImageFormat.Png);
            report.Flush();
            if (issues.Length == 0) continue;
            Console.WriteLine($"Review {pet.Id} {style} — {issues}");
            flagged++;
        }
        Console.WriteLine($"Path QA rendered {cast.Length * 2 * (Last + 1)} frames in {folder}");
        if (flagged > 0)
            throw new InvalidOperationException($"Review {flagged} trajectories in paths.csv");
    }

    static string Replay(Preferences settings, string id, string style, Graphics g, Font label, TextWriter report)
    {
        using var art = new PetRenderer();
        var follower = new Follower(53);
        const float dt = 1f / 60;
        float requested = settings.Size * .01f;
        int width = (int)MathF.Round(220 * requested);
        float scale = width / 220f;
        var pixels = new int[width * width];
        for (int i = 0; i < 90; i++) follower.Step(Input(0), settings, dt);

        int shots = 0, flight = 0, walls = 0, soft = 0, clipped = 0;
        bool wrongStyle = false, gripped = false;
        float gripError = 0;
        Vector2 oldHead = default, oldBody = default;
        int oldArea = 0;
        var bodyStep = new Peak();
        var headStep = new Peak();
        var areaChange = new Peak();
        for (int tick = 0; tick <= Last; tick++)
        {
            var input = Input(tick);
            var frame = follower.Step(input, settings, dt);
            var pose = frame.Pose;
            // Match CompanionApp.Advance, CompanionView.TryRender and Place.
            if (pose.Action == Act.Jump)
                frame = frame with { Origin = frame.Origin - Vector2.UnitY * (Choreography.JumpHeight * pose.Lift * requested) };
            if (pose.StrideDistance > 0) pose = pose with { Floor = frame.Origin / (scale * 2.36f) };
            var image = art.Render(settings, pose, requested);
            wrongStyle |= art.LiveFrame == settings.Sculpted;
            bool paw = pose.Action is Act.Left or Act.Right or Act.Both or Act.Drag;
            var point = CompanionView.Place(paw ? frame with { Contact = follower.Grip } : frame,
                paw ? follower.GripPoint : input.Position, Work, scale, art.Contact, art.Bounds);
            var origin = new Vector2(point.X, point.Y);
            if (follower.Grip == 1)
            {
                gripped = true;
                var contact = origin + new Vector2(art.Contact.X, art.Contact.Y) * scale;
                gripError = Math.Max(gripError, Vector2.Distance(contact, follower.GripPoint));
            }

            var (center, area, edge) = Measure(image, pixels);
            var head = origin + new Vector2(art.Head.X, art.Head.Y) * scale;
            var body = origin + center;
            if (area == 0 || art.HeadBounds.IsEmpty || !float.IsFinite(head.LengthSquared()))
                throw new InvalidOperationException($"Missing anatomy in {id} {style} at {tick}");
            bool wall = pose.Travel is TravelMode.Climb or TravelMode.Scramble or TravelMode.Grip;
            bool flying = pose.Travel == TravelMode.Fly && pose.Lift >= .75f;
            if (wall) walls++;
            if (flying) flight++;
            if (edge >= 160) clipped++;
            else if (edge > 0) soft++;
            bool jump = false;
            if (tick > 0)
            {
                float step = Vector2.Distance(body, oldBody), nod = Vector2.Distance(head, oldHead);
                bodyStep.Observe(step, tick);
                headStep.Observe(nod, tick);
                areaChange.Observe(100f * Math.Abs(area - oldArea) / oldArea, tick);
                // The fastest pointer segment covers eight physical pixels per tick.
                jump = step > 16 || nod > 18;
            }
            oldBody = body;
            oldHead = head;
            oldArea = area;

            int row = shots / 8, col = shots % 8;
            if (Rows[row].Ticks[col] != tick) continue;
            shots++;
            int x = Margin + col * Cell, y = Header + row * Cell;
            int left = x + (Cell - image.Width) / 2, top = y + Cell - image.Height - 1;
            g.DrawImageUnscaled(image, left, top);
            var cursor = input.Position - origin + new Vector2(left, top);
            var marker = Vector2.Clamp(cursor, new(x + 4, top + 4), new(x + Cell - 5, y + Cell - 5));
            if (marker == cursor) g.DrawEllipse(Pens.DeepPink, marker.X - 3, marker.Y - 3, 6, 6);
            else g.FillEllipse(Brushes.DeepPink, marker.X - 2, marker.Y - 2, 4, 4);
            string action = pose.Travel == TravelMode.Ground ? pose.Action.ToString() : pose.Travel.ToString();
            g.DrawString($"{tick} · {action} · {pose.Heading * 180 / MathF.PI:F0}°", label, Brushes.DimGray, x + 4, y + 4);
            if (jump || wall || edge >= 160) g.DrawRectangle(Pens.Crimson, x, y, Cell - 1, Cell - 1);
        }
        var flags = new List<string>();
        if (wrongStyle) flags.Add("wrong renderer");
        if (walls != 0) flags.Add("wall pose");
        if (Personality.For(settings).Travel == TravelMode.Fly && flight == 0) flags.Add("no flight");
        if (clipped != 0) flags.Add("opaque edge");
        if (bodyStep.Value > 16 || headStep.Value > 18) flags.Add("screen jump");
        if (!gripped || follower.Grip != 0 || gripError > .72f) flags.Add("grip or release");
        string issues = string.Join(" / ", flags);
        report.WriteLine(Invariant($"{id},{style},{Last + 1},{flight},{walls},{clipped},{soft},{bodyStep.Value:F2},{bodyStep.Tick},{headStep.Value:F2},{headStep.Tick},{areaChange.Value:F1},{areaChange.Tick},{gripError:F2},{issues}"));
        return issues;
    }

    // The center follows the painted body, independent of the transparent
    // margins. Keep soft shadows out of the area and displacement measurements.
    static (Vector2 Center, int Area, int Edge) Measure(Bitmap image, int[] pixels)
    {
        int width = image.Width;
        var data = image.LockBits(new(0, 0, width, width), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }
        finally { image.UnlockBits(data); }
        int edge = 0, area = 0, sx = 0, sy = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            int alpha = pixels[i] >>> 24;
            if (alpha == 0) continue;
            int x = i % width, y = i / width;
            if (x == 0 || x == width - 1 || y == 0 || y == width - 1)
                edge = Math.Max(edge, alpha);
            if (alpha < 160) continue;
            sx += x;
            sy += y;
            area++;
        }
        return (new Vector2(sx, sy) / Math.Max(1, area), area, edge);
    }

    struct Peak
    {
        public float Value;
        public int Tick;
        public void Observe(float value, int tick)
        {
            if (value > Value) (Value, Tick) = (value, tick);
        }
    }
}
