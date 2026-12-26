using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Numerics;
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
        Portraits(directory, renderer, anime: true);
        Spring(directory, renderer);
        Habitats(directory, renderer);
        Homecoming(directory, renderer);
        Reactions(directory, renderer);
        Playtime(directory, renderer, false);
        Playtime(directory, renderer, true);
    }

    static void Habitats(string directory, PetRenderer renderer)
    {
        const int side = 328, height = 284;
        using var sheet = new Bitmap(4 * side, 4 * height);
        using var g = Graphics.FromImage(sheet);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using var star = new SolidBrush(Color.FromArgb(175, 255, 235, 176));
        var rng = new Random(63);
        Species[] cast = [
            Species.Cat, Species.Bean, Species.Dog, Species.Bird,
            Species.Octopus, Species.Rabbit, Species.Penguin, Species.Duck,
            Species.Bear, Species.Fox, Species.Panda, Species.BlackCat,
            Species.Aviator, Species.Finch, Species.Mouse, Species.Hedgehog
        ];
        for (int i = 0; i < cast.Length; i++)
        {
            Species pet = cast[i];
            int x = i % 4 * side, y = i / 4 * height;
            bool night = (i % 4 + i / 4) % 2 == 1;
            var box = new Rectangle(x, y, side, height);
            using var sky = new LinearGradientBrush(box,
                night ? Color.FromArgb(24, 41, 57) : Color.FromArgb(255, 248, 216),
                night ? Color.FromArgb(62, 92, 95) : Color.FromArgb(233, 234, 189), 90);
            g.FillRectangle(sky, box);
            if (night)
                for (int j = 0; j < 36; j++)
                {
                    float d = rng.Next(1, 4);
                    g.FillEllipse(star, x + rng.Next(7, side - 7), y + rng.Next(7, height - 52), d, d);
                }
            using var home = new Habitat(pet);
            var pose = Choreography.Preview(night ? Act.Sleep : Act.Sit, 2.6f, i % 2 == 0 ? .2f : -.2f);
            home.Paint(g, renderer, new(x + 20, y + 6, 288, 264), 3.1f + i * .53f, pose,
                new(0, -Outing.BedHeight(pet)), 1);
        }
        sheet.Save(Path.Combine(directory, "homes.png"), ImageFormat.Png);
    }

    sealed class Habitat : IDisposable
    {
        readonly Bitmap house = new(576, 528, PixelFormat.Format32bppPArgb);
        readonly Bitmap livedIn = new(576, 528, PixelFormat.Format32bppPArgb);
        readonly Bitmap front = new(576, 528, PixelFormat.Format32bppPArgb);
        readonly Preferences options;

        public Habitat(Species pet)
        {
            options = new() { Pet = pet };
            CottageArt.Front(front, pet);
            CottageArt.Build(house, pet, 1, false, front);
        }

        public void Paint(Graphics g, PetRenderer renderer, RectangleF bounds, float time, Pose pose,
            Vector2 offset, float inside)
        {
            CottageArt.Occupy(livedIn, house, time, false);
            g.DrawImage(livedIn, bounds);
            var frame = renderer.Render(options, pose, 2, inside);
            float unit = bounds.Width / 288, scale = unit * (1 - .08f * inside);
            g.DrawImage(frame, bounds.X + (144 + offset.X) * unit - 110 * scale,
                bounds.Y + (244 + offset.Y) * unit - 145 * scale, 220 * scale, 220 * scale);
            CottageArt.ComposeFront(g, front, bounds, inside);
        }

        public void Dispose()
        {
            front.Dispose();
            livedIn.Dispose();
            house.Dispose();
        }
    }

    // Drive the same entrance, peek, nap and exit as the desktop. Start on
    // the doorstep and end at the same outside contact for a seamless loop.
    static void Homecoming(string directory, PetRenderer renderer)
    {
        Species[] cast = [Species.Bird, Species.BlackCat, Species.Aviator, Species.Rabbit];
        var visits = new Outing[cast.Length];
        var rooms = new Habitat[cast.Length];
        const int count = 165;
        try
        {
            for (int i = 0; i < cast.Length; i++)
            {
                rooms[i] = new(cast[i]);
                var trip = visits[i] = new Outing();
                trip.Start(Moss.Core.Activity.Build, new(i % 2 == 0 ? 1000 : 280, 500),
                    new(0, 0, 1280, 720), 1, false, pet: cast[i]);
                bool Doorstep() => trip.Current == Moss.Core.Activity.Home && Abs(trip.Ground.X - trip.Door.X) < 44;
                for (int j = 0; j < 2400 && !Doorstep(); j++) trip.Step(.02f);
                if (!Doorstep()) throw new Exception("Pet never reached its doorway.");
            }
            Movie(directory, "homecoming.gif", 960, 236, count, (g, index) =>
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.FromArgb(29, 41, 65));
                using var sky = new LinearGradientBrush(new Rectangle(0, 0, 960, 236),
                    Color.FromArgb(29, 41, 65), Color.FromArgb(64, 93, 98), 90);
                g.FillRectangle(sky, 0, 0, 960, 236);
                var rng = new Random(17);
                using var stars = new SolidBrush(Color.FromArgb(162, 255, 238, 185));
                for (int j = 0; j < 100; j++)
                {
                    int d = rng.Next(1, 4);
                    g.FillEllipse(stars, rng.Next(0, 960), rng.Next(5, 178), d, d);
                }
                for (int i = 0; i < cast.Length; i++)
                {
                    var trip = visits[i];
                    if (index == 121 + 3 * i) trip.LeaveHome();
                    var frame = trip.Active ? trip.Step(.04f) : new FollowerFrame(trip.Ground, new(), 0);
                    rooms[i].Paint(g, renderer, new(240 * i + 2, 6, 236, 216.33f),
                        index * .04f, frame.Pose, frame.Origin - trip.Door, trip.Inside);
                }
            });
        }
        finally { foreach (var room in rooms) room?.Dispose(); }
    }

    public static void Portraits(string directory, PetRenderer renderer, bool anime = false)
    {
        const int columns = 4, width = 316, height = 310, margin = 24;
        var pets = Enum.GetValues<Species>();
        int rows = (pets.Length + columns - 1) / columns;
        using var sheet = new Bitmap(columns * width + 2 * margin, rows * height + 2 * margin);
        using var g = Graphics.FromImage(sheet);
        g.Clear(anime ? Color.FromArgb(255, 242, 238) : Color.FromArgb(255, 251, 238));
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
            var options = new Preferences { Pet = pet, Effects = false, Anime = anime, Sculpted = true };
            var frame = renderer.Render(options, Choreography.Preview(action, seconds, angle), 4);
            var b = renderer.Bounds;
            float s = Min(226 / b.Width, 181 / b.Height);
            float left = cx - (b.Left + b.Width / 2) * s;
            float top = y + 197 - b.Bottom * s;
            g.DrawImage(frame, left, top, 220 * s, 220 * s);
            Label(g, Roster.Name(pet), new(x, y + 211, width, 42), anime ? Color.FromArgb(69, 37, 62) : Pine,
                35, Face.Title, StringAlignment.Center);
            Label(g, Roster.Kind(pet), new(x, y + 254, width, 32), anime ? Color.FromArgb(149, 72, 86) : Leaf,
                24, Face.Body, StringAlignment.Center);
        }
        sheet.Save(Path.Combine(directory, anime ? "anime.png" : "residents.png"), ImageFormat.Png);
    }

    const int Width = 960, Height = 192;

    public static void Spring(string directory, PetRenderer renderer)
    {
        const int length = 96, w = 960, h = 232;
        using var sky = new LinearGradientBrush(new Rectangle(0, 0, w, h),
            Color.FromArgb(255, 213, 215), Color.FromArgb(255, 246, 215), 90);
        using var sun = new SolidBrush(Color.FromArgb(255, 248, 209));
        using var far = new SolidBrush(Color.FromArgb(235, 180, 189));
        using var near = new SolidBrush(Color.FromArgb(181, 200, 170));
        using var lawn = new SolidBrush(Color.FromArgb(228, 230, 181));
        using var petal = new SolidBrush(Color.FromArgb(242, 137, 164));
        Movie(directory, "spring.gif", w, h, length, (g, i) =>
        {
            float u = i / (float)length;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            // Opaque edges keep GIF players from clearing the whole previous
            // frame when the antialiased gradient meets the canvas boundary.
            g.Clear(Color.FromArgb(255, 213, 215));
            g.FillRectangle(sky, 0, 0, w, h);
            g.FillEllipse(sun, 685, 25, 106, 106);
            for (int j = 0; j < 7; j++)
                g.FillEllipse(far, j * 168 - 105, 100 + 30 * Sin(2 * j), 275, 226);
            for (int j = 0; j < 13; j++)
                g.FillEllipse(near, j * 86 - 75, 123 - 17 * Cos(j), 164, 170);
            g.FillEllipse(lawn, -260, 143, 1500, 285);
            for (int j = 0; j < 30; j++)
            {
                float t = (u + j * .618f) % 1, a = Tau * t + j;
                var state = g.Save();
                g.TranslateTransform(j * 34 - 11 + 30 * Sin(a), t * (h + 26) - 13);
                g.RotateTransform(65 * Sin(a) + 30);
                g.FillEllipse(j % 3 == 0 ? sun : petal, -5, -2, 10, 2 + 3 * Abs(Sin(2 * a)));
                g.Restore(state);
            }
            void Draw(Species pet, Act action, int x, float scale, float offset, float heading)
            {
                float t = (u + offset) % 1;
                float angle = heading + .19f * Sin(Tau * t);
                var pose = Choreography.Preview(action, t * Choreography.Duration(action), angle);
                if (action == Act.Sit) pose = pose with { Listening = true, Beat = .5f + .5f * Sin(Tau * 6 * t) };
                var frame = renderer.Render(new() { Pet = pet, Anime = true }, pose, 2.4f);
                g.DrawImage(frame, x - 110 * scale, 192 - 145 * scale, 220 * scale, 220 * scale);
            }
            Draw(Species.Cat, Act.Wave, 99, 1.21f, .25f, .42f);
            Draw(Species.Octopus, Act.Dizzy, 292, 1.31f, .88f, .17f);
            Draw(Species.BlackCat, Act.Dance, 485, 1.22f, .09f, -.25f);
            Draw(Species.Aviator, Act.Pat, 678, 1.28f, .37f, -.36f);
            Draw(Species.Bean, Act.Sit, 862, 1.35f, .1f, -.33f);
        });
    }

    static void Reactions(string directory, PetRenderer renderer)
    {
        Movie(directory, "reactions.gif", 880, 242, 75, (g, i) =>
        {
            g.Clear(Color.FromArgb(255, 249, 227));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float u = i / 75f, t = Tau * u;
            using var stem = new Pen(Color.FromArgb(87, 137, 93), 6);
            using var leaf = new SolidBrush(Color.FromArgb(141, 184, 93));
            g.DrawLine(stem, 162, 0, 162, 242);
            for (int j = -2; j < 5; j++)
            {
                float y = (j + 2 * u) * 73;
                g.FillEllipse(leaf, 163, y, 20, 10);
                g.DrawLine(stem, 162, y + 12, 167, y + 8);
            }
            void Draw(Species pet, Pose pose, float center, float baseline, float scale)
            {
                var image = renderer.Render(new() { Pet = pet }, pose, 2.5f);
                g.DrawImage(image, center - 110 * scale, baseline - 145 * scale, 220 * scale, 220 * scale);
            }
            Draw(Species.Octopus, new(Act.Walk, 3 * u, u, .95f, 2 * t, 100,
                Direction: 1, Lift: 1, Travel: TravelMode.Grip), 94, 193, 1.51f);
            Draw(Species.Duck, Choreography.Preview(Act.Pat, u * Choreography.Duration(Act.Pat), .15f), 313, 204, 1.52f);
            Draw(Species.Bean, Choreography.Preview(Act.Dizzy, u * Choreography.Duration(Act.Dizzy), -.18f), 528, 204, 1.36f);
            Draw(Species.BlackCat, Choreography.Preview(Act.Wave, u * Choreography.Duration(Act.Wave), .4f),
                727, 204, 1.48f);
            g.TranslateTransform(815 + 21 * Cos(t), 68 + 23 * Sin(2 * t));
            g.ScaleTransform(1.36f, 1.36f);
            ToyArt.Paint(g, new(Moss.Core.Activity.Butterfly, u * 2.8f, .45f * Sin(t), 1, 1, 0, 1, false, true));
        });
    }

    static void Playtime(string directory, PetRenderer renderer, bool listening) =>
        Movie(directory, listening ? "listening.gif" : "playtime.gif", Width, Height, 75,
            (g, i) => Parade(g, renderer, i / 75f, listening));

    static void Movie(string directory, string filename, int width, int height, int frames, Action<Graphics, int> draw)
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
                "-s", $"{width}x{height}", "-framerate", "25", "-i", "pipe:0",
                // Reserve one palette entry for unchanged backdrop pixels in later frames.
                "-filter_complex", "split[a][b];[a]palettegen=reserve_transparent=1[p];[b][p]paletteuse=dither=bayer:bayer_scale=4",
                "-gifflags", "+transdiff", "-loop", "0", "-y", filename
            }
        }) ?? throw new InvalidOperationException("Could not start FFmpeg.");
        using var frame = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        var pixels = new byte[width * height * 4];
        using (var pipe = video.StandardInput.BaseStream)
        {
            for (int i = 0; i < frames; i++)
            {
                using (var g = Graphics.FromImage(frame)) draw(g, i);
                var bits = frame.LockBits(new(Point.Empty, frame.Size), ImageLockMode.ReadOnly, frame.PixelFormat);
                try { Marshal.Copy(bits.Scan0, pixels, 0, pixels.Length); }
                finally { frame.UnlockBits(bits); }
                pipe.Write(pixels);
            }
        }
        video.WaitForExit();
        if (video.ExitCode != 0) throw new InvalidOperationException($"FFmpeg exited with code {video.ExitCode}.");
    }

    static void Parade(Graphics g, PetRenderer renderer, float u, bool listening)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        MeadowStrip(g, listening ? 0 : u);
        ReadOnlySpan<Species> cast = listening ? [Species.Cat, Species.Finch, Species.BlackCat,
            Species.Octopus, Species.Dog, Species.Bear] : [Species.Bean, Species.Octopus, Species.Rabbit,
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
            if (listening)
            {
                float pulse = .5f + .5f * Sin(Tau * (6 * u - i * .043f));
                float angle = .34f * Cos(Tau * (u - i * .11f));
                pose = Choreography.Preview(Act.Sit, 1.5f + .38f * Cos(Tau * t), angle)
                    with { Listening = true, Beat = .12f + .88f * pulse * pulse };
            }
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
