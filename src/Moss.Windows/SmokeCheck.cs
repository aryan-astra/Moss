using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Moss.Core;

namespace Moss.Windows;

// The build script reports this exit code for either published executable.
// Keep the check independent of the desktop, preference store and audio device.
internal static class SmokeCheck
{
    private enum Stage { Icon = 1, Residents = 2, DuckGestures = 3, Habitat = 4, Toys = 5, Clips = 6, Audio = 7, Anime = 8, Work = 9 }

    internal static int Run()
    {
        var stage = Stage.Icon;
        try
        {
            using var icon = Program.LoadIcon(new Size(16, 16));
            stage = Stage.Residents;
            using var renderer = new PetRenderer();
            foreach (var companion in Roster.Companions)
            {
                var frame = renderer.Render(companion.Select(new()), Choreography.Preview(Act.Speak, .3f, .45f), .68f);
                if (!renderer.LiveFrame || frame.GetPixel(0, 0).A != 0 || frame.GetPixel(frame.Width / 2, frame.Height / 2).A == 0)
                    return (int)stage;
            }

            stage = Stage.Anime;
            foreach (var companion in Roster.Companions)
            {
                var pose = new Pose(Act.Wave, Progress: .4f, Listening: true);
                var frame = renderer.Render(companion.Select(new() { Anime = true }), pose, .56f);
                if (!renderer.LiveFrame || renderer.HeadBounds.IsEmpty || renderer.Headset == null ||
                    frame.GetPixel(frame.Width / 2, frame.Height / 2).A == 0)
                    return (int)stage;
            }

            stage = Stage.DuckGestures;
            var duck = new Preferences { Pet = Species.Duck };
            var pat = renderer.Render(duck, Choreography.Preview(Act.Pat, .55f, .2f), .68f);
            var head = renderer.Head;
            if (pat.GetPixel(pat.Width / 2, pat.Height / 2).A == 0) return (int)stage;
            var dizzy = renderer.Render(duck, Choreography.Preview(Act.Dizzy, .55f, .2f), .68f);
            if (dizzy.GetPixel(dizzy.Width / 2, dizzy.Height / 2).A == 0 || head == renderer.Head)
                return (int)stage;

            stage = Stage.Habitat;
            if (!OccupiedHome(renderer)) return (int)stage;
            stage = Stage.Work;
            var desk = renderer.Render(new() { Pet = Species.Bean, Outfit = Outfit.Sweater, Mittens = true },
                new(Act.Sit, Seated: 1), 1, workFrame: new(1, 1, LeftCap: 3));
            if (!renderer.LiveFrame || desk.GetPixel(80, 150).A < 200 ||
                desk.GetPixel(154, 150).A < 200 || !renderer.Bounds.Contains(154, 150)) return (int)stage;
            stage = Stage.Toys;
            if (!ToysVisible()) return (int)stage;
            stage = Stage.Clips;
            if (!EmbeddedClips()) return (int)stage;
            stage = Stage.Audio;
            if (!Mix(new(Species.Cat, Act.Speak)) || !Mix(new(Species.Duck, Act.Pat)) ||
                !Mix(new(Species.Duck, Act.Dizzy)) || !Mix(new(Species.Bird, Act.Speak, "quire")) ||
                !Mix(new(Species.Bean, SoundCue.Victory))) return (int)stage;
            return 0;
        }
        catch { return (int)stage; }
    }

    private static bool OccupiedHome(PetRenderer renderer)
    {
        const Species pet = Species.Cat;
        const float scale = .56f;
        using var front = new Bitmap(161, 148, PixelFormat.Format32bppPArgb);
        using var house = new Bitmap(161, 148, PixelFormat.Format32bppPArgb);
        using var scene = new Bitmap(161, 148, PixelFormat.Format32bppPArgb);
        CottageArt.Front(front, pet);
        CottageArt.Build(house, pet, 1, false, front);
        CottageArt.Occupy(scene, house, .5f, false);
        // The body must cover the back cushion while the front rim stays visible.
        var cushion = scene.GetPixel(80, 116);
        if (cushion.A < 200 || scene.GetPixel(0, 0).A != 0) return false;
        var sleeper = renderer.Render(new() { Pet = pet }, new Pose(Act.Sleep, Time: 2, Progress: 1), scale * .92f, 1);
        int x = (scene.Width - sleeper.Width) / 2;
        int y = (int)MathF.Round((244 - Outing.BedHeight(pet)) * scale - sleeper.Width * 145f / 220);
        using (var g = Graphics.FromImage(scene))
        {
            g.DrawImageUnscaled(sleeper, x, y);
            CottageArt.ComposeFront(g, front, new RectangleF(Point.Empty, scene.Size), 1);
        }
        return scene.GetPixel(80, 116) != cushion &&
            front.GetPixel(80, 135).A == 255 && scene.GetPixel(80, 135) == front.GetPixel(80, 135);
    }

    private static bool ToysVisible()
    {
        using var frame = new Bitmap(96, 96, PixelFormat.Format32bppPArgb);
        foreach (var kind in new[] { Activity.Yarn, Activity.Football, Activity.Bubble, Activity.Butterfly, Activity.VillainBall })
        {
            using (var g = Graphics.FromImage(frame))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(48, 48);
                ToyArt.Paint(g, new(kind, .21f, .6f, -1, 1, 0, 0, false, true));
            }
            if (frame.GetPixel(48, 48).A == 0 || frame.GetPixel(0, 0).A != 0) return false;
        }
        return true;
    }

    private static bool EmbeddedClips()
    {
        // Missing recordings can fall back to synthesis, so check the manifest separately.
        string[] clips = ["Aviator", "Bean", "Bear", "Bird", "BlackCat", "Cat", "Dog", "Finch",
            "Hedgehog", "Mouse", "Octopus", "Penguin", "Purr", "Bubble", "Cushion", "Hinge",
            "Latch", "Timber", "Wings", "Wool", "Capybara", "Chirp", "Fold", "Frog", "Hoot", "Mew",
            "Mrow", "Paper", "Paw", "PawBrush", "Peep", "Shell", "Silk", "Snuffle", "Trill"];
        foreach (var name in clips)
        {
            using var stream = typeof(SoundDesign).Assembly.GetManifestResourceStream($"Voice.{name}");
            if (stream == null || stream.Length is < 4 or > SoundMixer.Rate * 6 || stream.Length % 2 != 0)
                return false;
        }
        return true;
    }

    private static bool Mix(SoundEvent sound)
    {
        var samples = SoundDesign.Render(sound, 41);
        var mixer = new SoundMixer();
        mixer.Add(samples);
        var output = new short[samples.Length];
        return samples.All(float.IsFinite) && mixer.Read(output, 100) && !mixer.Active && output.Any(v => v != 0);
    }
}
