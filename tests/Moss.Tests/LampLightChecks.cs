using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;
using Moss.Windows;

internal static class LampLightChecks
{
    public static void Run()
    {
        CheckFalloff();
        using var renderer = new PetRenderer();
        foreach (bool sculpted in new[] { false, true })
        foreach (var pet in Roster.Companions)
        {
            var options = pet.Select(new Preferences { Sculpted = sculpted, Outline = false, Effects = false });
            var frame = renderer.Render(options, new Pose(), .56f);
            string label = $"{pet.Id}, sculpted={sculpted}";
            if (renderer.LiveFrame == sculpted) throw new Exception($"Unexpected renderer for {label}");

            // Use the actual rounded frame size and screen-space anatomy, as on a left-hand display.
            Point origin = new(-1720, -480);
            float scale = frame.Width / 220f;
            Rectangle Screen(RectangleF box) => Rectangle.FromLTRB(
                origin.X + (int)MathF.Round(box.Left * scale), origin.Y + (int)MathF.Round(box.Top * scale),
                origin.X + (int)MathF.Round(box.Right * scale), origin.Y + (int)MathF.Round(box.Bottom * scale));
            var head = Screen(renderer.HeadBounds);
            var body = Screen(renderer.Bounds);
            var light = new LampLight(new(head.Left - 12, head.Top - 8), 1, 1);
            var original = MemoryMarshal.Cast<int, uint>(PortraitChecks.Copy(frame).AsSpan());
            var pixels = original.ToArray();
            light.Apply(pixels, frame.Size, origin, head, body);
            CheckAlpha(original, pixels, label);

            // Count the face interior and lower body separately so a warm rim alone cannot pass.
            // Sculpted coats can be translucent, and saturated yellows can change only in green.
            var face = Rectangle.Inflate(head, -head.Width / 4, -head.Height / 4);
            int faceLit = 0, bodyLit = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i] >> 24 < 200 || pixels[i] == original[i]) continue;
                int x = origin.X + i % frame.Width, y = origin.Y + i / frame.Width;
                if (face.Contains(x, y)) faceLit++;
                else if (body.Contains(x, y) && y >= head.Bottom) bodyLit++;
            }
            if (faceLit < 8 || bodyLit < 8)
                throw new Exception($"Lamp missed {label} ({faceLit} face and {bodyLit} lower body pixels lit)");
        }
    }

    static void CheckFalloff()
    {
        const int width = 64, height = 48;
        var original = new uint[width * height];
        Array.Fill(original, 0xff808080u);
        // Include all coverages of premultiplied white, from transparent through opaque.
        for (uint a = 0; a < 256; a++) original[a] = a * 0x01010101u;
        const int left = 24 * width + 12, right = 24 * width + 51;
        original[left + 1] = 0xff101010;
        original[left + 2] = 0xffffffff;

        uint[] Shade(LampLight light, Point origin = default, bool reaches = true)
        {
            var bounds = new Rectangle(origin, new Size(width, height));
            var head = new Rectangle(origin.X + 16, origin.Y + 4, 32, 20);
            if (light.Reaches(bounds) != reaches) throw new Exception($"Wrong lamp reach for {light}");
            var pixels = original.ToArray();
            light.Apply(pixels, bounds.Size, origin, head, bounds);
            CheckAlpha(original, pixels, light.ToString());
            if (!reaches && !pixels.AsSpan().SequenceEqual(original))
                throw new Exception($"Unlit pixels changed for {light}");
            return pixels;
        }

        var near = new LampLight(new Vector2(-12, 24), 1, 1);
        Shade(near with { Heat = 0 }, reaches: false);
        Shade(near with { Source = new(2000, 24) }, reaches: false);
        var lit = Shade(near);
        var moved = Shade(near with { Source = near.Source + new Vector2(-1920, -1080) }, new(-1920, -1080));
        if (!lit.AsSpan().SequenceEqual(moved)) throw new Exception("Light changed across monitor origins");
        var opposite = Shade(near with { Source = new(width + 12, 24) });
        if (Warmth(lit[left]) <= Warmth(lit[right]) || Warmth(opposite[left]) >= Warmth(opposite[right]))
            throw new Exception("Warm side did not follow the bulb");
        if (Warmth(lit[left + 1]) <= 0 || Warmth(lit[left + 2]) <= 0)
            throw new Exception("Dark or white coat lost the warm cast");
        var dim = Shade(near with { Heat = .5f });
        var distant = near with { Source = new(-150, 24) };
        var far = Shade(distant);
        var scaled = Shade(distant with { Dpi = 2 });
        if (Warmth(dim[left]) <= 0 || Warmth(dim[left]) >= Warmth(lit[left]) ||
            Warmth(far[left]) >= Warmth(lit[left]) || Warmth(far[left]) >= Warmth(scaled[left]))
            throw new Exception("Lamp falloff did not track brightness, distance or display scale");
    }

    static int Warmth(uint pixel) => (int)((pixel >> 16) & 255) - (int)(pixel & 255);

    static void CheckAlpha(ReadOnlySpan<uint> before, ReadOnlySpan<uint> after, string label)
    {
        for (int i = 0; i < before.Length; i++)
        {
            uint pixel = after[i], alpha = pixel >> 24;
            if (alpha != before[i] >> 24 || alpha <= 110 && pixel != before[i])
                throw new Exception($"Lamp changed opacity or a shadow at pixel {i} for {label}");
            if ((pixel & 255) > alpha || ((pixel >> 8) & 255) > alpha || ((pixel >> 16) & 255) > alpha)
                throw new Exception($"Invalid premultiplied pixel {i} for {label}");
        }
    }
}
