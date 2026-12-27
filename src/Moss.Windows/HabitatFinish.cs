using System.Buffers;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

// Bake the light into each stationary layer. Both sides of the resting
// surface use the pet's upper-left key light and the same material space.
internal static class HabitatFinish
{
    internal static void Apply(Bitmap frame, Species pet, bool front, HomeDecor decor)
    {
        int w = frame.Width, h = frame.Height;
        if (w < 3 || h < 3) return;
        bool premultiplied = frame.PixelFormat == PixelFormat.Format32bppPArgb;
        var format = premultiplied ? PixelFormat.Format32bppPArgb : PixelFormat.Format32bppArgb;
        var data = frame.LockBits(new(0, 0, w, h), ImageLockMode.ReadWrite, format);
        try { Light(data, pet, front, premultiplied, decor); }
        finally { frame.UnlockBits(data); }
    }

    // The foreground lip typically fills only the bottom sixth of the layer.
    // Include a full blur margin, then skip the remaining transparent rows.
    static unsafe void Light(BitmapData data, Species pet, bool front, bool premultiplied, HomeDecor decor)
    {
        int w = data.Width, h = data.Height;
        float scale = w / 288f;
        int seam = Math.Max(1, (int)Round(2.25f * scale));
        int roll = Math.Max(2, (int)Round(9 * scale));
        byte* pixels = (byte*)data.Scan0;
        int first = 0;
        while (first < h && Empty(pixels + first * data.Stride, w)) first++;
        if (first == h) return;
        first = Math.Max(0, first - 2 * (seam + roll));
        pixels += first * data.Stride;
        h -= first;

        var pool = ArrayPool<float>.Shared;
        var fine = pool.Rent(w * h);
        var broad = pool.Rent(w * h);
        var scratch = pool.Rent(w * h);
        try
        {
            for (int y = 0; y < h; y++)
            {
                int* row = (int*)(pixels + y * data.Stride);
                for (int x = 0; x < w; x++)
                {
                    int c = row[x], alpha = c >>> 24;
                    // Ignore translucent floor shadows and reflected glows.
                    // Painted seams and shaded recesses sit below the surface.
                    float coverage = Math.Clamp((alpha - 106) / 149f, 0, 1);
                    float tone = (c >> 16 & 255) * .36f + (c >> 8 & 255) * .49f + (c & 255) * .15f;
                    if (premultiplied && alpha is > 106 and < 255) tone *= 255f / alpha;
                    fine[y * w + x] = coverage * (.33f + .67f * Math.Clamp((tone - 48) / 151, 0, 1));
                }
            }

            // Two scales of curvature: an entire bolster, stone or beam and
            // the stitching, end grain and joints molded into its surface.
            Blur(fine, scratch, fine, w, h, seam);
            Blur(fine, scratch, fine, w, h, seam);
            Blur(fine, scratch, broad, w, h, roll);
            Blur(broad, scratch, broad, w, h, roll);

            // Keep an unlit copy so the narrow seams can pick up reflected
            // color from either side without depending on scan direction.
            var pigment = MemoryMarshal.Cast<float, int>(scratch.AsSpan());
            for (int y = 0; y < h; y++)
                new ReadOnlySpan<int>(pixels + y * data.Stride, w).CopyTo(pigment[(y * w)..]);

            bool glazed = pet is Species.Penguin or Species.Octopus or Species.Aviator;
            bool pile = pet is Species.Cat or Species.BlackCat or Species.Rabbit;
            int step = Math.Max(1, (int)Round(1.4f * scale));
            int down = step * w;
            int side = Math.Max(1, (int)Round(3.6f * scale));
            int diag = Math.Max(1, (int)Round(2.5f * scale));
            ReadOnlySpan<int> offsets = [side, -side, side * w, -side * w,
                diag * (w + 1), diag * (w - 1), -diag * (w + 1), -diag * (w - 1)];
            float detail = 2.2f * seam / step, shape = 1.75f * roll / step;
            float unit = 1 / scale;
            for (int y = step; y < h - step; y++)
            {
                int* row = (int*)(pixels + y * data.Stride);
                float v = (y + first) * unit;
                for (int x = step; x < w - step; x++)
                {
                    int c = row[x], alpha = c >>> 24;
                    if (alpha <= 106) continue;
                    float u = x * unit;
                    int i = x + y * w;
                    float dx = (fine[i + step] - fine[i - step]) * detail
                        + (broad[i + step] - broad[i - step]) * shape - (u - 136) * .0035f;
                    float dy = (fine[i + down] - fine[i - down]) * detail
                        + (broad[i + down] - broad[i - down]) * shape - (v - (front ? 222 : 155)) * .003f;
                    float nz = 1 / Sqrt(1 + dx * dx + dy * dy);
                    float key = (.37f * dx + .64f * dy + .68f) * nz;
                    float gloss = Max(0, (.21f * dx + .35f * dy + .91f) * nz);
                    gloss *= gloss;
                    gloss *= gloss;
                    gloss *= gloss;
                    gloss *= gloss;

                    float grain = Grain(u, v);
                    int red = c >> 16 & 255, green = c >> 8 & 255, blue = c & 255;
                    if (alpha == 255 && red + 2 * green + blue < 430
                        && x >= side && y >= side && x < w - side && y < h - side)
                        Bounce(pigment, i, offsets, ref red, ref green, ref blue);
                    if (!pile && !glazed && red > green && green > blue)
                    {
                        // Follow the boards and the upright grain of a trunk.
                        float along = pet is Species.Fox or Species.Mouse ? v : u;
                        float across = pet is Species.Fox or Species.Mouse ? u : v;
                        grain += .42f * Sin(across * 1.6f + .13f * along + 1.4f * Sin(.08f * along));
                    }
                    float tint = (alpha - 106) / 149f;
                    float tone = .72f + .38f * key + grain * (pile ? .075f : .052f);
                    float shine = gloss * (glazed ? 34 : 24) + (1 - nz) * 12;
                    float level = (tone - 1) * tint;
                    int cap = premultiplied ? alpha : 255;
                    // The bedding, sill and the inside wall all catch the
                    // same indirect light. Keep the color premultiplied.
                    if (decor == HomeDecor.Moonlight)
                    {
                        red = (int)(.68f * red + .12f * blue);
                        green = (int)(.81f * green + .10f * blue);
                        blue = (int)(.84f * blue + .16f * cap);
                    }
                    else if (decor == HomeDecor.Lanterns)
                    {
                        red = (int)(.92f * red + .08f * cap);
                        green = (int)(.92f * green + .06f * red);
                        blue = (int)(.80f * blue + .04f * red);
                    }
                    shine *= tint * (cap / 255f);
                    row[x] = (alpha << 24)
                        | (Math.Min(cap, (int)(red * (1 + level) + shine + .5f)) << 16)
                        | (Math.Min(cap, (int)(green * (1 + level) + shine * .91f + .5f)) << 8)
                        | Math.Min(cap, (int)(blue * (1 + .84f * level) + shine * .82f + .5f));
                }
            }
        }
        finally
        {
            pool.Return(fine);
            pool.Return(broad);
            pool.Return(scratch);
        }
    }

    static unsafe bool Empty(byte* row, int width)
    {
        for (int x = 0; x < width; x++)
            if (row[x * 4 + 3] > 106) return false;
        return true;
    }

    static void Bounce(ReadOnlySpan<int> source, int i, ReadOnlySpan<int> offsets,
        ref int red, ref int green, ref int blue)
    {
        int dr = 0, dg = 0, db = 0;
        foreach (int offset in offsets)
        {
            int c = source[i + offset];
            if (c >>> 24 < 225) continue;
            dr += (c >> 16 & 255) - red;
            dg += (c >> 8 & 255) - green;
            db += (c & 255) - blue;
        }
        float contrast = Math.Clamp((dr + 2 * dg + db) / 1200f, 0, 1);
        float mix = .095f * (1 - (red + 2 * green + blue) / 430f) * contrast;
        red += (int)(dr * mix);
        green += (int)(dg * mix);
        blue += (int)(db * mix);
    }

    // Stable in model space across preview sizes and monitor changes.
    static float Grain(float x, float y)
    {
        uint n = unchecked((uint)((int)(x * 1.6f) * 374761393 + (int)(y * 1.6f) * 668265263));
        n = unchecked((n ^ (n >> 13)) * 1274126177u);
        return (n >> 24) / 255f - .5f;
    }

    static void Blur(float[] source, float[] work, float[] result, int w, int h, int radius)
    {
        float weight = 1f / (radius * 2 + 1);
        for (int y = 0; y < h; y++)
        {
            int start = y * w;
            float sum = 0;
            for (int x = -radius; x < w; x++)
            {
                if (x + radius < w) sum += source[start + x + radius];
                if (x > radius) sum -= source[start + x - radius - 1];
                if (x >= 0) work[start + x] = sum * weight;
            }
        }
        for (int x = 0; x < w; x++)
        {
            float sum = 0;
            for (int y = -radius; y < h; y++)
            {
                if (y + radius < h) sum += work[(y + radius) * w + x];
                if (y > radius) sum -= work[(y - radius - 1) * w + x];
                if (y >= 0) result[y * w + x] = sum * weight;
            }
        }
    }
}
