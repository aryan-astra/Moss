using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;
using static System.MathF;
using static Moss.Windows.StudioArt;

// Optional README export. The test suite and app do not need FFmpeg.
internal static class Gallery
{
    public static void Export(string directory)
    {
        Directory.CreateDirectory(directory);
        using var renderer = new PetRenderer();
        Portraits(directory, renderer);
        Cottages(directory, renderer);
        Playtime(directory, renderer);
    }

    static void Cottages(string directory, PetRenderer renderer)
    {
        const int width = 1312, height = 288;
        using var scene = new Bitmap(width, height);
        using var g = Graphics.FromImage(scene);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using var sky = new LinearGradientBrush(new Rectangle(0, 0, width, height),
            Color.FromArgb(25, 39, 64), Color.FromArgb(111, 110, 150), 90);
        g.FillRectangle(sky, 0, 0, width, height);
        using var distant = new SolidBrush(Color.FromArgb(50, 78, 84));
        using var hill = new SolidBrush(Pine);
        using var star = new SolidBrush(Color.FromArgb(230, 255, 236, 182));
        var rng = new Random(24);
        for (int i = 0; i < 165; i++)
        {
            int x = rng.Next(width), y = rng.Next(180), d = rng.Next(1, 4);
            g.FillEllipse(star, x, y, d, d);
        }
        for (int i = 0; i < 8; i++)
            g.FillEllipse(distant, i * 212 - 140, 150 + rng.Next(33), 400, 242);
        for (int i = 0; i < 9; i++)
            g.FillEllipse(hill, i * 165 - 90, 202 + rng.Next(16), 311, 169);

        using var house = new Bitmap(576, 528);
        using var lit = new Bitmap(576, 528);
        var options = new Preferences { Pet = Species.BlackCat };
        var outing = new Outing();
        outing.Start(Moss.Core.Activity.Build, new(344, 229), new(0, 0, 420, 260), 1, false);
        float[] times = [1.92f, 5.3f, 11.75f, 22f];
        int tick = 0;
        FollowerFrame frame = default;
        for (int i = 0; i < times.Length; i++)
        {
            while (tick < times[i] * 60)
            {
                frame = outing.Step(1f / 60);
                tick++;
            }
            const float scale = .9f;
            float door = i * 322 + 199;
            CottageArt.Build(house, options.Pet, outing.Progress, false);
            if (outing.Progress >= 1) CottageArt.Occupy(lit, house, times[i], false);
            g.DrawImage(outing.Progress >= 1 ? lit : house, door - 144 * scale, 241 - 244 * scale, 288 * scale, 264 * scale);
            var pet = renderer.Render(options, frame.Pose, 2.5f);
            var offset = frame.Origin - outing.Door;
            g.DrawImage(pet, door + (offset.X - 110) * scale, 241 + (offset.Y - 145) * scale, 220 * scale, 220 * scale);
        }
        scene.Save(Path.Combine(directory, "cottage.png"), ImageFormat.Png);
    }

    static void Portraits(string directory, PetRenderer renderer)
    {
        const int columns = 4, width = 316, height = 310, margin = 24;
        var pets = Enum.GetValues<Species>();
        int rows = (pets.Length + columns - 1) / columns;
        using var sheet = new Bitmap(columns * width + 2 * margin, rows * height + 2 * margin);
        using var g = Graphics.FromImage(sheet);
        g.Clear(Color.FromArgb(255, 251, 238));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        for (int i = 0; i < pets.Length; i++)
        {
            int x = margin + i % columns * width, y = margin + i / columns * height;
            int cx = x + width / 2;
            var pet = pets[i];
            var (action, seconds, angle) = pet switch
            {
                Species.Cat => (Act.Idle, .38f, .53f),
                Species.Bean or Species.Mouse => (Act.Idle, 1.48f, .34f),
                Species.Dog => (Act.Idle, 1.48f, -.49f),
                Species.Octopus or Species.Finch => (Act.Wave, .74f, .4f),
                Species.Rabbit or Species.Hedgehog => (Act.Idle, .27f, -.65f),
                Species.Fox => (Act.Idle, .3f, .72f),
                Species.BlackCat => (Act.Sit, .7f, -.47f),
                _ => (Act.Idle, .26f, i % columns < 2 ? .38f : -.52f)
            };
            var options = new Preferences { Pet = pet, Effects = false };
            var frame = renderer.Render(options, Choreography.Preview(action, seconds, angle), 4);
            var b = renderer.Bounds;
            float s = Min(226 / b.Width, 181 / b.Height);
            float left = cx - (b.Left + b.Width / 2) * s;
            float top = y + 197 - b.Bottom * s;
            g.DrawImage(frame, left, top, 220 * s, 220 * s);
            Label(g, Roster.Name(pet), new(x, y + 211, width, 42), Pine, 35, Face.Title, StringAlignment.Center);
            Label(g, Roster.Kind(pet), new(x, y + 254, width, 32), Leaf, 24, Face.Body, StringAlignment.Center);
        }
        sheet.Save(Path.Combine(directory, "residents.png"), ImageFormat.Png);
    }

    const int Width = 960, Height = 192;

    static void Playtime(string directory, PetRenderer renderer)
    {
        // Stream the uncompressed frames directly to a single deterministic palette pass.
        using var video = Process.Start(new ProcessStartInfo("ffmpeg")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetFullPath(directory),
            RedirectStandardInput = true,
            ArgumentList =
            {
                "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgra",
                "-s", $"{Width}x{Height}", "-framerate", "25", "-i", "pipe:0",
                "-filter_complex", "split[a][b];[a]palettegen[p];[b][p]paletteuse=dither=bayer:bayer_scale=4",
                "-loop", "0", "-y", "playtime.gif"
            }
        }) ?? throw new InvalidOperationException("Could not start FFmpeg.");
        using var frame = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        var pixels = new byte[Width * Height * 4];
        const int frames = 75;
        using (var pipe = video.StandardInput.BaseStream)
        {
            for (int i = 0; i < frames; i++)
            {
                using (var g = Graphics.FromImage(frame)) Parade(g, renderer, i / (float)frames);
                var bits = frame.LockBits(new(Point.Empty, frame.Size), ImageLockMode.ReadOnly, frame.PixelFormat);
                try { Marshal.Copy(bits.Scan0, pixels, 0, pixels.Length); }
                finally { frame.UnlockBits(bits); }
                pipe.Write(pixels);
            }
        }
        video.WaitForExit();
        if (video.ExitCode != 0) throw new InvalidOperationException($"FFmpeg exited with code {video.ExitCode}.");
    }

    static void Parade(Graphics g, PetRenderer renderer, float u)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        MeadowStrip(g, u);
        ReadOnlySpan<Species> cast = [Species.Bean, Species.Octopus, Species.Rabbit,
            Species.BlackCat, Species.Aviator, Species.Finch];
        float previousRight = 0;
        for (int i = 0; i < cast.Length; i++)
        {
            var pet = cast[i];
            var action = pet is Species.Rabbit or Species.Finch ? Act.Bound : Act.Walk;
            float t = u + .133f + .137f * i;
            float heading = .57f + .14f * Sin(Tau * t);
            var gait = Choreography.Preview(action, t * Choreography.Duration(action), heading);
            // Strides repeat exactly. Let breathing, glances and blinks run on a
            // separate periodic clock so these also meet at the loop boundary.
            var pose = Choreography.Preview(action, 1 + .77f * Cos(Tau * t), heading)
                with { Progress = gait.Progress, Phase = gait.Phase };
            var image = renderer.Render(new() { Pet = pet, Effects = false }, pose, 2.6f);
            float s = pet switch
            {
                Species.Rabbit => 1.04f,
                Species.BlackCat => 1.09f,
                Species.Octopus => 1.29f,
                _ => 1.18f
            };
            float cx = (i + .5f) * Width / cast.Length;
            float x = cx - 110 * s, y = 154 - 145 * s;
            var b = renderer.Bounds;
            if (x + b.Left * s < previousRight + 8 || x + b.Right * s > Width - 4 ||
                y + b.Top * s < 4 || y + b.Bottom * s > Height - 4)
                throw new InvalidOperationException($"{pet} clipped or overlapping at {u:P1} of the loop.");
            previousRight = x + b.Right * s;
            g.DrawImage(image, x, y, 220 * s, 220 * s);
        }
    }

    static void MeadowStrip(Graphics g, float u)
    {
        g.Clear(Color.FromArgb(251, 240, 210));
        using var cloud = new SolidBrush(Color.FromArgb(255, 252, 232));
        using var sun = new SolidBrush(Color.FromArgb(255, 218, 142));
        g.FillEllipse(sun, 762, 22, 57, 57);
        for (int i = 0; i < 5; i++)
        {
            int x = 24 + i * 211, y = 23 + i * 71 % 39;
            float size = i % 2 == 0 ? .74f : 1.18f;
            g.FillEllipse(cloud, x, y, 90 * size, 10 * size);
            g.FillEllipse(cloud, x + 14 * size, y - 7 * size, 42 * size, 15 * size);
            g.FillEllipse(cloud, x + 36 * size, y - 12 * size, 34 * size, 20 * size);
        }
        using var hills = new SolidBrush(Color.FromArgb(224, 223, 163));
        using var turf = new SolidBrush(Color.FromArgb(203, 218, 146));
        for (int i = 0; i < 5; i++) g.FillEllipse(hills, i * 285 - 165, 75 + i * 43 % 27, 450, 154);
        for (int i = 0; i < 6; i++) g.FillEllipse(turf, i * 221 - 168, 116 - i * 7 % 15, 425, 151);
        using var grass = new SolidBrush(Color.FromArgb(162, 191, 108));
        using var leaf = new SolidBrush(Color.FromArgb(135, 172, 94));
        using var pollen = new SolidBrush(Color.FromArgb(233, 165, 47));
        for (int i = 0; i < 6; i++)
        {
            float x = (i - u) * 240;
            g.FillEllipse(grass, x + 36, 129, 16, 3);
            g.FillEllipse(grass, x + 162, 175, 22, 4);
            g.FillEllipse(grass, x + 190, 171, 10, 3);
            g.FillEllipse(grass, x + 114, 140, 9, 2);
            g.FillPolygon(leaf, new PointF[] { new(x + 88, 186), new(x + 75, 176), new(x + 86, 179),
                new(x + 85, 171), new(x + 90, 180), new(x + 98, 175), new(x + 93, 186) });
            g.FillEllipse(cloud, x + 3, 177, 11, 7);
            g.FillEllipse(cloud, x + 5, 175, 7, 11);
            g.FillEllipse(pollen, x + 6, 178, 5, 5);
            g.FillEllipse(cloud, x + 19, 174, 5, 4);
        }
    }
}
