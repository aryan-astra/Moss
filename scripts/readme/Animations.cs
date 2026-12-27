using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using Moss.Core;
using Moss.Windows;
using static System.MathF;
using static Moss.Windows.StudioArt;

internal static class Animations
{
    const int Width = 920, Height = 248;

    public static void Export(string output)
    {
        using var renderer = new PetRenderer();
        Chase(output, renderer);
        Gestures(output, renderer);
        Wave(output, renderer);
    }

    static void Chase(string output, PetRenderer renderer)
    {
        // Two full tail swishes at Midnight's default tempo.
        const int count = 167, fps = 25, click = 46, scroll = 124;
        var pet = Program.Pet("midnight") with { Size = 150 };
        var follower = new Follower(17);
        using var meadow = Landscape();
        using var ink = new Pen(Pine, 3.5f) { LineJoin = LineJoin.Round };
        using var cream = new SolidBrush(Paper);
        using var arrow = new GraphicsPath();
        arrow.AddPolygon(new Point[] { new(0, 0), new(4, 36), new(13, 27), new(21, 41),
            new(29, 36), new(21, 23), new(33, 21) });

        // Let the follower settle on the same path it will take at the end of the loop.
        for (int i = 0; i < count; i++) Step(i);
        Movie(output, "midnight.gif", count, fps, (g, i) =>
        {
            var (pointer, frame) = Step(i);
            float scale = pet.Size / 100f;
            var pose = frame.Pose with { Floor = frame.Origin / (scale * 2.36f) };
            var image = renderer.Render(pet, pose, 3);
            if (!renderer.LiveFrame) throw new InvalidOperationException(LiveArt.Failure ?? "Missing Midnight frame.");
            var point = CompanionView.Place(frame with { Contact = follower.Grip }, follower.GripPoint,
                new(0, 0, Width, Height), scale, renderer.Contact, renderer.Bounds);
            g.DrawImageUnscaled(meadow, 0, 0);
            g.DrawImage(image, point.X, point.Y, 220 * scale, 220 * scale);

            g.TranslateTransform(pointer.X, pointer.Y);
            if (i >= click && i < click + 9)
            {
                float t = (i - click) / 9f;
                using var flash = new Pen(Color.FromArgb((int)(255 * (1 - t)), Paper), 4);
                float r = 12 + 34 * t;
                g.DrawEllipse(flash, -r, -r, 2 * r, 2 * r);
            }
            if (i >= scroll && i < scroll + 15)
            {
                float u = (i - scroll) / 15f;
                using var cue = new Pen(Color.FromArgb((int)(255 * Sin(PI * u)), Pine), 4)
                    { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                float y = 8 + 12 * u;
                for (int k = 0; k < 2; k++, y += 11)
                    g.DrawLines(cue, new PointF[] { new(-33, y), new(-24, y + 7), new(-15, y) });
            }
            g.FillPath(cream, arrow);
            g.DrawPath(ink, arrow);
        });

        (Vector2, FollowerFrame) Step(int i)
        {
            float u = Ramp((i - 3) / 36f) - Ramp((i - 80) / 36f);
            var pointer = new Vector2(118 + 666 * u, 136 + 8 * Sin(Tau * u));
            var sample = new PointerSample(pointer, Pressed: i == click ? Buttons.Left : Buttons.None,
                Wheel: i == scroll ? -120 : 0);
            return (pointer, follower.Step(sample, pet, 1f / fps));
        }

        static float Ramp(float u) => u <= 0 ? 0 : u >= 1 ? 1 : u * u * (3 - 2 * u);
    }

    static void Gestures(string output, PetRenderer renderer)
    {
        const int count = 60;
        var cast = new[]
        {
            ("inky", Act.Dizzy, .085f, 1.34f, "#ffe8dc"),
            ("skipper", Act.Pat, .32f, 1.33f, "#ffefbf"),
            ("maple", Act.Wave, .43f, 1.34f, "#f5ebd8"),
            ("moss", Act.Sit, .02f, 1.44f, "#dfeec8")
        };
        Movie(output, "gestures.gif", count, 20, (g, i) =>
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            for (int j = 0; j < cast.Length; j++)
            {
                var (id, action, offset, scale, color) = cast[j];
                var pet = Program.Pet(id) with { Anime = true };
                float u = (i / (float)count + offset) % 1;
                float heading = .27f - .18f * j + .22f * Sin(Tau * u);
                // Keep breathing and gaze periodic while each action runs one full cycle.
                var pose = Choreography.Preview(action, 1.18f + .72f * Sin(Tau * u), heading)
                    with { Progress = u };
                if (action == Act.Sit)
                    pose = pose with { Listening = true, Beat = Pow(.5f + .5f * Cos(5 * Tau * u), 2) };
                var image = renderer.Render(pet, pose, 2.6f);
                if (!renderer.LiveFrame) throw new InvalidOperationException(LiveArt.Failure ?? $"Missing frame for {id}.");

                int w = Width / cast.Length, x = j * w;
                using var paper = new SolidBrush(ColorTranslator.FromHtml(color));
                g.FillRectangle(paper, x, 0, w, Height);
                g.DrawImage(image, x + w / 2 - 110 * scale, 175 - 145 * scale, 220 * scale, 220 * scale);
                Label(g, Roster.Current(pet).Name, new(x, 199, w, 38), Pine, 25, Face.Title, StringAlignment.Center);
            }
        });
    }

    // Pass one wave diagonally through the live roster. Fit each pet once
    // so a moving paw never changes the scale or shifts the baseline.
    static void Wave(string output, PetRenderer renderer)
    {
        const int columns = 8, w = Width / columns, h = 116, wave = 20;
        var cast = Roster.Companions;
        int rows = (cast.Count + columns - 1) / columns;
        var style = new Preferences { Effects = false, Outline = false };
        var frames = new RectangleF[cast.Count];
        using var still = new Bitmap(Width, rows * h, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(still))
        {
            g.Clear(Paper);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            for (int i = 0; i < cast.Count; i++)
            {
                var image = Portrait(i, 0);
                int x = i % columns * w, y = i / columns * h;
                var b = renderer.Bounds;
                float scale = Math.Min(90 / b.Width, 73 / b.Height);
                frames[i] = new(x + w / 2f - (b.Left + b.Width / 2) * scale, y + 83 - b.Bottom * scale,
                    220 * scale, 220 * scale);
                g.DrawImage(image, frames[i]);
                string name = cast[i].Name;
                Label(g, name, new(x, y + 87, w, 23), Pine, name.Length > 12 ? 10.5f : name.Length > 10 ? 12 : 14,
                    Face.Title, StringAlignment.Center);
            }
        }

        Movie(output, "wave.gif", (columns - 1) * 6 + (rows - 1) * 4 + wave + 8, 16, (g, frame) =>
        {
            g.DrawImageUnscaled(still, 0, 0);
            for (int i = 0; i < cast.Count; i++)
            {
                int age = frame - i % columns * 6 - i / columns * 4;
                if (age <= 0 || age >= wave) continue;
                g.SetClip(new Rectangle(i % columns * w, i / columns * h, w, 87));
                g.Clear(Paper);
                g.DrawImage(Portrait(i, age / (float)wave), frames[i]);
                g.ResetClip();
            }
        }, rows * h);

        Bitmap Portrait(int i, float progress)
        {
            var pet = cast[i];
            float pulse = Sin(PI * progress);
            var pose = Choreography.Preview(Act.Wave, .4f + .4f * pulse, i % columns < 4 ? .34f : -.34f)
                with { Progress = progress };
            var image = renderer.Render(pet.Select(style), pose, 1.8f);
            if (!renderer.LiveFrame || renderer.Bounds.IsEmpty)
                throw new InvalidOperationException($"Missing wave for {pet.Name}. {LiveArt.Failure}");
            return image;
        }
    }

    static Bitmap Landscape()
    {
        var bitmap = new Bitmap(Width, Height);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var sky = new LinearGradientBrush(new Rectangle(0, 0, Width, Height),
            Color.FromArgb(244, 239, 204), Color.FromArgb(255, 214, 147), 90f);
        g.FillRectangle(sky, 0, 0, Width, Height);
        using var glow = new SolidBrush(Color.FromArgb(65, Paper));
        using var light = new SolidBrush(Color.FromArgb(255, 251, 216));
        for (int r = 69; r >= 39; r -= 15)
            g.FillEllipse(r == 39 ? light : glow, 685 - r, 79 - r, 2 * r, 2 * r);
        for (int i = 0; i < 4; i++)
        {
            int x = 26 + 248 * i, y = 62 - 27 * (i % 2);
            g.FillEllipse(light, x, y, 123, 11);
            g.FillEllipse(light, x + 20, y - 11, 52, 20);
            g.FillEllipse(light, x + 50, y - 17, 43, 24);
        }
        using var far = new SolidBrush(Color.FromArgb(211, 204, 138));
        using var near = new SolidBrush(Color.FromArgb(154, 179, 111));
        using var grass = new SolidBrush(Color.FromArgb(207, 220, 140));
        for (int i = 0; i < 5; i++) g.FillEllipse(far, i * 250 - 144, 92 + 26 * Sin(i * 2), 404, 196);
        for (int i = 0; i < 6; i++) g.FillEllipse(near, i * 205 - 134, 137 - 21 * Sin(i * 3.8f), 349, 171);
        g.FillEllipse(grass, -256, 166, 1432, 269);
        using var leaf = new SolidBrush(Color.FromArgb(135, 166, 92));
        for (int i = 0; i < 14; i++)
        {
            int x = 22 + 66 * i, y = 239 - i * 43 % 20;
            g.FillEllipse(leaf, x, y, 20, 4);
            g.FillEllipse(leaf, x + 24, y - 4, 10, 3);
            if (i % 3 == 1) continue;
            g.FillEllipse(light, x - 12, y - 9, 12, 6);
            g.FillEllipse(light, x - 9, y - 12, 6, 12);
            g.FillEllipse(Brushes.Goldenrod, x - 8, y - 8, 4, 4);
        }
        // Keep the path uncluttered and frame both ends with small woodland plants.
        foreach (int side in new[] { 1, -1 })
        {
            var state = g.Save();
            g.TranslateTransform(side == 1 ? 0 : Width, 0);
            g.ScaleTransform(side, 1);
            using var pine = new SolidBrush(Leaf);
            g.FillEllipse(pine, -140, 211, 228, 127);
            g.FillEllipse(leaf, -57, 181, 79, 86);
            g.FillEllipse(pine, 12, 197, 26, 68);
            g.FillEllipse(leaf, 46, 223, 59, 51);
            foreach (var (x, y) in new[] { (17, 198), (40, 230), (65, 226) })
            {
                g.FillEllipse(light, x - 10, y - 4, 20, 8);
                g.FillEllipse(light, x - 4, y - 10, 8, 20);
                g.FillEllipse(Brushes.Goldenrod, x - 3, y - 3, 6, 6);
            }
            g.Restore(state);
        }
        return bitmap;
    }

    // Stream only our offscreen bitmap to FFmpeg. One palette for the full loop keeps
    // the static background stable so GIF can skip unchanged pixels between frames.
    static void Movie(string output, string file, int frames, int fps, Action<Graphics, int> draw, int height = Height)
    {
        using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
            ArgumentList =
            {
                "-loglevel", "error", "-f", "image2pipe", "-framerate", fps.ToString(), "-vcodec", "bmp", "-i", "pipe:0",
                "-filter_complex", "split[a][b];[a]palettegen[p];[b][p]paletteuse=dither=none",
                "-gifflags", "+transdiff", "-loop", "0", "-y", Path.Combine(output, file)
            }
        }) ?? throw new InvalidOperationException("FFmpeg required.");
        using var frame = new Bitmap(Width, height, PixelFormat.Format24bppRgb);
        using (var pipe = ffmpeg.StandardInput.BaseStream)
        {
            for (int i = 0; i < frames; i++)
            {
                using (var g = Graphics.FromImage(frame))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    draw(g, i);
                }
                frame.Save(pipe, ImageFormat.Bmp);
            }
        }
        ffmpeg.WaitForExit();
        if (ffmpeg.ExitCode != 0) throw new InvalidOperationException($"FFmpeg failed to create {file}.");
    }
}
