using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Moss.Core;
using Moss.Windows;
using static Moss.Windows.StudioArt;

internal static class LiveGallery
{
    public static void Export(string folder)
    {
        Directory.CreateDirectory(folder);
        using var renderer = new PetRenderer();
        Portraits(renderer, folder, anime: false);
        Portraits(renderer, folder, anime: true);
    }

    private static void Portraits(PetRenderer renderer, string folder, bool anime)
    {
        const int columns = 8, width = 280, height = 272, margin = 24;
        var cast = Roster.Companions;
        int rows = (cast.Count + columns - 1) / columns;
        using var sheet = new Bitmap(columns * width + 2 * margin, rows * height + 2 * margin);
        using var g = Graphics.FromImage(sheet);
        g.Clear(anime ? Color.FromArgb(255, 245, 242) : Color.FromArgb(255, 251, 240));
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var ink = anime ? Color.FromArgb(82, 43, 68) : Pine;
        var style = new Preferences { Anime = anime, Effects = false, Outline = false };
        for (int i = 0; i < cast.Count; i++)
        {
            var pet = cast[i];
            int x = margin + i % columns * width, y = margin + i / columns * height;
            var pose = pet.Pet switch
            {
                Species.Aviator when pet.Guest => Choreography.Preview(Act.Left, .2f, .32f),
                Species.BlackCat when pet.Id == "midnight" => Choreography.Preview(Act.Sit, .65f, .48f),
                Species.BlackCat or Species.Fox => Choreography.Preview(Act.Idle, .38f, .56f),
                Species.Bear => Choreography.Preview(Act.Idle, .48f, -.34f),
                Species.Dog or Species.Octopus => Choreography.Preview(Act.Right, .18f, -.36f),
                Species.Finch or Species.Penguin => Choreography.Preview(Act.Wave, .71f, .28f),
                Species.Mouse or Species.Bean => Choreography.Preview(Act.Idle, 1.44f, .12f),
                _ => Choreography.Preview(Act.Idle, .4f, i % columns < 3 ? .43f : -.43f)
            };
            var image = renderer.Render(pet.Select(style), pose, 4);
            if (!renderer.LiveFrame || renderer.Bounds.IsEmpty)
                throw new InvalidOperationException($"No live portrait for {pet.Name}. {LiveArt.Failure}");

            // Center the silhouette, including tails and wings, with feet on a shared baseline.
            var b = renderer.Bounds;
            float scale = Math.Min(218 / b.Width, 186 / b.Height);
            float left = x + width / 2 - (b.Left + b.Width / 2) * scale;
            float top = y + 194 - b.Bottom * scale;
            g.DrawImage(image, left, top, 220 * scale, 220 * scale);
            float titleSize = pet.Name.Length > 12 ? 25 : pet.Name.Length > 10 ? 29 : 34;
            Label(g, pet.Name, new(x, y + 207, width, 45), ink, titleSize, Face.Title, StringAlignment.Center);
        }
        string file = anime ? "residents-live-anime.png" : "residents-live.png";
        sheet.Save(Path.Combine(folder, file), ImageFormat.Png);
    }
}
