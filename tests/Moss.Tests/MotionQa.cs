using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Numerics;
using Moss.Core;
using Moss.Windows;
using static System.FormattableString;

// Optional, deterministic comparison sheets. Run the same command with two
// different output directories to compare a change at identical input ticks.
internal static class MotionQa
{
    const int Rows = 8, Cell = 140, Margin = 140, Header = 48;
    const int PetSize = 56;
    const float Scale = PetSize * .01f;
    static readonly Rectangle Work = new(-1920, 0, 1920, 1080);
    static readonly (string Title, Pose Pose)[] Views =
    [
        ("Walk", Choreography.Preview(Act.Walk, .12f, -MathF.PI / 2)),
        ("Run", Choreography.Preview(Act.Run, .25f, 2.34f)),
        ("Left", new(Act.Left, Progress: .43f, Heading: -.75f, AimX: -32, AimY: -18)),
        ("Right", new(Act.Right, Progress: .43f, Heading: MathF.PI / 2, AimX: 36)),
        ("Both", new(Act.Both, Progress: .43f, Heading: MathF.PI, AimY: -42)),
        ("Drag", new(Act.Drag, Progress: 1, Heading: -2.4f, AimX: -30, AimY: -30))
    ];
    static readonly (int Tick, string Title)[] Samples =
    [
        (0, "Press"), (13, "Reach"), (14, "Grab"), (23, "High hold"), (34, "Pull"),
        (43, "Pinned"), (50, "Release"), (56, "Return"), (70, "Free")
    ];

    public static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        using var art = new PetRenderer();
        using var trace = File.CreateText(Path.Combine(folder, "grip.csv"));
        using var summary = File.CreateText(Path.Combine(folder, "summary.csv"));
        trace.WriteLine("id,style,tick,action,progress,heading,grip,cursorX,cursorY,pawX,pawY,headX,headY,cursorErrorPx,gripErrorPx,headStepPx,pawGapPx,islandPx,edgeAlpha");
        summary.WriteLine("id,style,frames,edgeFrames,maxIslandPx,maxPawGapPx,holdErrorPx,maxLockedErrorPx,grabHeadStepPx,releaseHeadStepPx,maxHeadStepPx");
        var cast = Roster.Companions;
        using var font = new Font("Segoe UI", 10, FontStyle.Bold);
        using var text = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        foreach (bool anime in new[] { false, true })
        for (int first = 0; first < cast.Count; first += Rows)
        {
            string style = anime ? "anime" : "original";
            int count = Math.Min(Rows, cast.Count - first);
            using var sheet = new Bitmap(Margin + Cell * (Views.Length + Samples.Length), Header + Cell * count);
            using var g = Graphics.FromImage(sheet);
            g.Clear(Color.FromArgb(245, 247, 250));
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            void Label(string title, int x, int y, int height) =>
                g.DrawString(title, font, Brushes.MidnightBlue, new RectangleF(x, y, Cell, height), text);
            Label(style, 0, 0, Header);
            for (int col = 0; col < Views.Length; col++) Label(Views[col].Title, Margin + Cell * col, 0, Header);
            for (int col = 0; col < Samples.Length; col++)
                Label($"{Samples[col].Title} · {Samples[col].Tick}", Margin + Cell * (Views.Length + col), 0, Header);
            for (int row = 0; row < count; row++)
            {
                var pet = cast[first + row];
                var options = pet.Select(new() { Size = PetSize, Gap = 26, Anime = anime, Outline = false, Effects = false });
                int y = Header + row * Cell;
                if (row % 2 == 0) g.FillRectangle(Brushes.White, 0, y, sheet.Width, Cell);
                Label(pet.Name, 0, y, Cell);
                Compare(art, options, g, y, trace, summary, pet.Id, style);
            }
            g.DrawLine(Pens.LightSlateGray, Margin + Views.Length * Cell, 0, Margin + Views.Length * Cell, sheet.Height);
            sheet.Save(Path.Combine(folder, $"{style}-{first / Rows + 1:00}.png"), ImageFormat.Png);
            summary.Flush();
            trace.Flush();
        }
        Console.WriteLine($"Motion QA captured {cast.Count} companions in both styles in {folder}");
    }

    static void Compare(PetRenderer art, Preferences options, Graphics g, int y,
        TextWriter trace, TextWriter summary, string id, string style)
    {
        int frames = 0, edges = 0, island = 0;
        float gap = 0, holdError = 0, lockedError = 0, grabStep = 0, releaseStep = 0, headStep = 0;
        int width = (int)MathF.Round(220 * Scale);
        float scale = width / 220f;
        var queue = new int[width * width];
        Image Render(Pose pose, out Ink ink)
        {
            var image = art.Render(options, pose, Scale);
            if (!art.LiveFrame || art.Bounds.IsEmpty || art.HeadBounds.IsEmpty || art.Contact.IsEmpty)
                throw new InvalidOperationException($"Missing live frame for {id} {style} {pose}. {LiveArt.Failure}");
            ink = Inspect(image, art.Contact, queue);
            frames++;
            if (ink.EdgeAlpha > 0) edges++;
            island = Math.Max(island, ink.Island);
            if (pose.Action is Act.Left or Act.Right or Act.Both or Act.Drag)
                gap = Math.Max(gap, ink.PawGap);
            return image;
        }

        for (int col = 0; col < Views.Length; col++)
        {
            var image = Render(Views[col].Pose, out _);
            int pad = (Cell - image.Width) / 2;
            g.DrawImageUnscaled(image, Margin + col * Cell + pad, y + pad);
        }
        // Probe each octant, including the profile and rear views.
        for (int i = 0; i < 8; i++)
        foreach (var action in new[] { Act.Left, Act.Right, Act.Both, Act.Drag })
        {
            float angle = i * MathF.PI / 4;
            float phase = action == Act.Drag ? 1 : i % 2 == 0 ? .43f : .72f;
            Render(new(action, Progress: phase, Heading: angle, AimX: 42 * MathF.Sin(angle),
                AimY: 42 * MathF.Cos(angle)), out _);
        }

        // Start directly below the pointer, let the pet turn to face us, then
        // reach up, hold still, drag diagonally and release. One frame per tick.
        const float dt = 1f / 60;
        var follower = new Follower(53);
        var cursor = new Vector2(-960, 540);
        follower.Resume(cursor + new Vector2(0, 80), Scale);
        for (int i = 0; i < 120; ++i) follower.Step(new(cursor), options, dt);
        Vector2 previousHead = default;
        bool pinned = false;
        for (int tick = 0; tick <= Samples[^1].Tick; tick++)
        {
            if (tick is >= 25 and < 45) cursor += new Vector2(1, -3);
            var held = tick < 50 ? Buttons.Left : Buttons.None;
            var frame = follower.Step(new(cursor, held), options, dt);
            var pose = frame.Pose;
            // Match CompanionView.TryRender and CompanionApp.Update. Only
            // the moving grip pins the window, even when a strike connects.
            if (pose.StrideDistance > 0 && !pose.ReducedMotion)
                pose = pose with { Floor = frame.Origin / (scale * 2.36f) };
            var image = Render(pose, out var ink);
            bool pawAction = pose.Action is Act.Left or Act.Right or Act.Both or Act.Drag;
            var point = CompanionView.Place(pawAction ? frame with { Contact = follower.Grip } : frame,
                pawAction ? follower.GripPoint : cursor, Work, scale, art.Contact, art.Bounds);
            Vector2 Screen(PointF p) => new(point.X + p.X * scale, point.Y + p.Y * scale);
            Vector2 paw = Screen(art.Contact), head = Screen(art.Head);
            float error = Vector2.Distance(cursor, paw);
            float gripError = Vector2.Distance(follower.GripPoint, paw);
            float step = tick == 0 ? 0 : Vector2.Distance(previousHead, head);
            previousHead = head;
            headStep = Math.Max(headStep, step);
            if (tick is >= 13 and <= 23) grabStep = Math.Max(grabStep, step);
            if (tick == 23) holdError = error;
            if (tick == 50) releaseStep = step;
            if (follower.Grip == 1)
            {
                pinned = true;
                lockedError = Math.Max(lockedError, gripError);
            }
            trace.WriteLine(Invariant($"{id},{style},{tick},{pose.Action},{pose.Progress:F3},{pose.Heading:F3},{follower.Grip:F3},{cursor.X},{cursor.Y},{paw.X:F2},{paw.Y:F2},{head.X:F2},{head.Y:F2},{error:F2},{gripError:F2},{step:F2},{ink.PawGap:F2},{ink.Island},{ink.EdgeAlpha}"));
            int col = Array.FindIndex(Samples, s => s.Tick == tick);
            if (col < 0) continue;
            // Hold the cursor fixed on the sheet. Recentring on the artwork
            // would conceal a body snap while the paw crossed the target.
            int x = Margin + (Views.Length + col) * Cell;
            int cx = x + Cell / 2, cy = y + 29;
            g.SetClip(new Rectangle(x, y, Cell, Cell));
            g.DrawImageUnscaled(image, cx + point.X - (int)cursor.X, cy + point.Y - (int)cursor.Y);
            g.DrawEllipse(Pens.DeepPink, cx - 3, cy - 3, 6, 6);
            g.ResetClip();
        }
        summary.WriteLine(Invariant($"{id},{style},{frames},{edges},{island},{gap:F2},{holdError:F2},{lockedError:F2},{grabStep:F2},{releaseStep:F2},{headStep:F2}"));
        if (!pinned || follower.Grip != 0 || lockedError > .72f)
            throw new InvalidOperationException($"Lost grip or release for {id} {style} ({lockedError:F2} px)");
        // At the default desktop size allow a pixel for rounding and a
        // small gap between a deliberate pair of fingertips. Check the
        // artwork itself as well as the mathematical pointer anchor.
        if (edges != 0 || island > 4 || gap > 3.25f || holdError > 1.25f)
            throw new InvalidOperationException($"{id} {style} had {edges} clipped frames, " +
                $"a {island}px detached part, a {gap:F2}px paw gap and {holdError:F2}px hold error");
        if (grabStep > 6 || releaseStep > 4 || headStep > 12)
            throw new InvalidOperationException($"{id} {style} jumped during the gesture " +
                $"(grab {grabStep:F2}px, release {releaseStep:F2}px, peak {headStep:F2}px)");
    }

    // A paw marker may lie between two hands and some accessories are
    // intentionally separate. Report distances and island sizes for review.
    // Ignore shadows and translucent coverage when testing connectivity.
    readonly record struct Ink(float PawGap, int Island, int EdgeAlpha);

    static Ink Inspect(Bitmap image, PointF paw, int[] queue)
    {
        var pixels = PortraitChecks.Copy(image);
        int width = image.Width;
        float px = paw.X * width / 220 - .5f, py = paw.Y * width / 220 - .5f;
        int edge = 0, largest = 0, island = 0;
        float gap = 0;
        for (int i = 0; i < width; ++i)
        {
            edge = Math.Max(edge, Math.Max(pixels[i] >>> 24, pixels[^(1 + i)] >>> 24));
            edge = Math.Max(edge, Math.Max(pixels[i * width] >>> 24, pixels[(i + 1) * width - 1] >>> 24));
        }
        for (int start = 0; start < pixels.Length; start++)
        {
            if (pixels[start] >>> 24 < 160) continue;
            queue[0] = start;
            pixels[start] = 0;
            int size = 1;
            float nearest = float.MaxValue;
            for (int next = 0; next < size; next++)
            {
                int i = queue[next], x = i % width, y = i / width;
                nearest = Math.Min(nearest, (x - px) * (x - px) + (y - py) * (y - py));
                for (int v = Math.Max(0, y - 1); v <= Math.Min(width - 1, y + 1); ++v)
                for (int u = Math.Max(0, x - 1); u <= Math.Min(width - 1, x + 1); ++u)
                {
                    int neighbor = v * width + u;
                    if (pixels[neighbor] >>> 24 < 160) continue;
                    queue[size++] = neighbor;
                    pixels[neighbor] = 0;
                }
            }
            if (size > largest)
            {
                island = largest;
                largest = size;
                gap = MathF.Sqrt(nearest);
            }
            else island = Math.Max(island, size);
        }
        if (largest == 0) throw new InvalidOperationException("Frame contains no solid body");
        return new(gap, island, edge);
    }
}
