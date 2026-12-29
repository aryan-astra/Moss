using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

internal static class PortraitChecks
{
    public static void Run()
    {
        SculptedChecks.Run();
        using var art = new PetRenderer();
        CheckGalleryCrops(art);
        CheckSeatedOutfits(art);
        foreach (var pet in new[] { Species.Cat, Species.BlackCat })
        foreach (float angle in new[] { -.52f, 0, .52f })
        {
            var cat = new Preferences { Pet = pet, Sculpted = true, Softness = 90, Outline = false, Effects = false };
            int mouth = pet == Species.Cat ? 0x582935 : 0xd49993;
            int[] portrait = Copy(art.Render(cat, new Pose(Heading: angle), 2));
            if (portrait.Count(pixel => pixel == (int)(0xff000000u | (uint)mouth)) < 8)
                throw new Exception($"The sculpted {pet} lost its smile at {angle} radians");
        }
        var canary = new Preferences { Sculpted = true, Softness = 0, Pet = Species.Finch, Effects = false, Outline = false };
        var flight = new Pose(Act.Run, Speed: 350, Phase: .45f, Travel: TravelMode.Fly, Lift: 1);
        foreach (float scale in new[] { .56f, 1.6f })
        {
            var front = Canary(new Pose());
            float folded = art.Bounds.Width;
            int eyes = front.Count(Black);
            if (eyes < 10 || Canary(new Pose(Blink: 1)).Count(Black) >= eyes / 2)
                throw new Exception("Ayush's eyes should read as open or closed at both sizes");
            Canary(flight);
            if (art.Bounds.Width < folded * 1.5f)
                throw new Exception("Canary wings stayed folded in flight");
            Canary(flight with { Heading = MathF.PI }, rear: true);
            Canary(new Pose(Heading: MathF.PI), rear: true);

            int[] Canary(Pose pose, bool rear = false)
            {
                var pixels = Copy(art.Render(canary, pose, scale));
                foreach (var coat in Enum.GetValues<Coat>())
                {
                    var swatch = Copy(art.Render(canary with { Coat = coat }, pose, scale));
                    if (!pixels.AsSpan().SequenceEqual(swatch))
                        throw new Exception($"{coat} recolored Ayush");
                }
                // Exclude translucent shadows and edge pixels. From behind
                // even the eyes and their highlights must be out of view.
                int solid = pixels.Count(c => c >>> 24 == 255);
                int yellow = pixels.Count(Gold);
                if (solid == 0 || yellow < solid * (rear ? .99f : .90f))
                    throw new Exception($"Canary plumage lost its gold color ({yellow}/{solid})");
                return pixels;
            }
        }
    }

    static void CheckGalleryCrops(PetRenderer art)
    {
        foreach (var pet in Roster.Companions)
        foreach (bool sculpted in new[] { false, true })
        foreach (bool anime in new[] { false, true })
        {
            using var tile = ChoiceTile.Portrait(art, pet.Select(new Preferences { Sculpted = sculpted, Anime = anime }));
            var pixels = Copy(tile);
            int width = tile.Width;
            if (pixels.AsSpan(0, width).ContainsAnyExcept(0) || pixels.AsSpan(^width).ContainsAnyExcept(0) ||
                Enumerable.Range(1, tile.Height - 2).Any(y => pixels[y * width] != 0 || pixels[(y + 1) * width - 1] != 0))
                throw new Exception($"The gallery clipped {pet.Id} or its shadow, sculpted={sculpted}, anime={anime}");
        }
    }

    internal static bool Gold(int pixel)
    {
        var c = Color.FromArgb(pixel);
        return c.A == 255 && c.R > 120 && c.G > 65 && c.G < c.R + 15 && c.G > c.B * 1.5f;
    }

    static bool Black(int pixel)
    {
        var c = Color.FromArgb(pixel);
        return c.A == 255 && c.R < 48 && c.G < 48 && c.B < 48;
    }

    // The renderer reuses the same surface on consecutive frames.
    static void CheckSeatedOutfits(PetRenderer art)
    {
        // Cuffs alone used to pass a whole-frame tint check when the
        // chest clipped through a shirt or both legs hid the scarf.
        foreach (bool sculpted in new[] { false, true })
        {
            string[] pets = sculpted
                ? ["snorlax", "tiger", "ragdoll", "shorthair", "bobtail", "lion", "midnight"]
                : ["pip", "pug", "retriever", "collie", "ember", "maple", "boba"];
            foreach (var id in pets)
            {
                var options = Roster.Companions.First(p => p.Id == id).Select(new Preferences
                {
                    Sculpted = sculpted, Anime = false, Outline = false, Effects = false,
                    Outfit = sculpted ? Outfit.Sweater : Outfit.Scarf, Thread = ThreadColor.Pine
                });
                var pose = Choreography.Preview(options, Act.Sit, .84f, 0);
                var frame = art.Render(options, pose, 1);
                var pine = Copy(frame);
                var berry = Copy(art.Render(options with { Thread = ThreadColor.Berry }, pose, 1));
                int cloth = 0;
                const int strip = 12;
                for (int y = 0; y < frame.Height; y++)
                for (int x = (frame.Width - strip) / 2; x < (frame.Width + strip) / 2; x++)
                {
                    int i = y * frame.Width + x;
                    var a = Color.FromArgb(pine[i]);
                    var b = Color.FromArgb(berry[i]);
                    if (b.R - a.R > 25 && a.G > b.G) cloth++;
                }
                if (cloth < strip * (sculpted ? 16 : 8))
                    throw new Exception($"{id} hid the front of its {options.Outfit} when seated ({cloth} pixels)");
            }
        }
    }

    internal static int[] Copy(Bitmap bitmap)
    {
        int[] pixels = new int[bitmap.Width * bitmap.Height];
        var data = bitmap.LockBits(new(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }
        finally { bitmap.UnlockBits(data); }
        return pixels;
    }
}
