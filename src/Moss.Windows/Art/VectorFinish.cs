using System.Drawing.Imaging;
using Moss.Core;

namespace Moss.Windows;

internal sealed partial class VectorCanvas
{
    float[] distance = [];
    readonly BitmapData bitmapData = new();

    // Measure only the drawing. Changing sticker, lift or bedding never
    // moves the pointer target or the clamp against the monitor edge.
    internal static Rectangle Measure(ReadOnlySpan<uint> pixels, int size)
    {
        int left = size, top = size, right = 0, bottom = 0;
        for (int y = 0; y < size; y++)
        {
            var row = pixels.Slice(y * size, size);
            int x = row.IndexOfAnyExcept(0u);
            if (x < 0) continue;
            left = Math.Min(left, x);
            right = Math.Max(right, row.LastIndexOfAnyExcept(0u) + 1);
            top = Math.Min(top, y);
            bottom = y + 1;
        }
        return top == size ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right, bottom);
    }

    unsafe void Finish(Bitmap image, float scale, Preferences options, Pose pose, float shelter, float inset)
    {
        int size = image.Width;
        image.LockBits(new(0, 0, size, size), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb, bitmapData);
        try
        {
            var pixels = new Span<uint>((void*)bitmapData.Scan0, size * size);
            var body = Measure(pixels, size);
            Bounds = new(body.X / scale, body.Y / scale, body.Width / scale, body.Height / scale);
            if (body.IsEmpty) return;

            float rim = options.Outline ? 1 - shelter : 0;
            float lift = pose.ReducedMotion || options.ReducedMotion ? 0 : Math.Clamp(pose.Lift, 0, 1);
            float weight = (.38f + .16f * shelter) * (1 - lift) * (1 - lift);
            if (weight == 0 && rim == 0 && shelter == 0) return;

            // Keep the fading shadow on the ground as the window rises.
            float rise = (pose.Action == Act.Jump ? Choreography.JumpHeight : 28) * lift;
            float cx = 110 * scale, cy = (147 + inset + rise) * scale;
            float rx = (options.Pet is Species.Mouse or Species.Finch ? 36 : 44) * scale;
            float ry = .255f * rx;
            // Rotate an elliptical pool of shade on the same floor as the
            // legs. Compression happens after rotation in the rig's camera.
            float forward = 1, depth = 0, across = 1;
            if (footCount > 0)
            {
                (forward, depth) = MathF.SinCos(pose.Heading);
                if (pose.StrideDistance > 0)
                {
                    depth /= .62f;
                    float length = MathF.Sqrt(forward * forward + depth * depth);
                    forward /= length;
                    depth /= length;
                }
                ry = .62f * rx;
                across = 2.2f;
                weight *= .67f;
            }
            int pad = (int)MathF.Ceiling((footCount > 0 ? 14 : 7) * scale) + 1;
            var area = Rectangle.Inflate(body, pad, pad);
            if (weight > 0)
                area = Rectangle.Union(area, Rectangle.FromLTRB((int)(cx - rx), (int)(cy - ry),
                    (int)(cx + rx) + 1, (int)(cy + ry) + 1));
            area.Intersect(new Rectangle(0, 0, size, size));
            if (rim > 0 || shelter > 0) Silhouette(pixels, size, area);

            float pressure = weight * Math.Max(0, 1 - rise / 7);
            Span<float> contacts = footCount > 0 && pressure > 0 ? stackalloc float[size] : [];
            for (int y = area.Top; y < area.Bottom; y++)
            {
                if (!contacts.IsEmpty) ContactShadows(contacts, scale, y, pressure, rise);
                float dy = (y + .5f - cy) / ry;
                float low = Math.Clamp((y / scale - 103) / 42, 0, 1);
                float light = 1 - shelter * (.045f + .12f * low);
                int index = y * size + area.Left;
                int d = (y - area.Top + 1) * (area.Width + 2) + 1;
                for (int x = area.Left; x < area.Right; x++, index++, d++)
                {
                    uint pixel = pixels[index];
                    if (shelter > 0 && pixel != 0)
                        pixels[index] = (pixel & 0xff000000) |
                            ((uint)(((pixel >> 16) & 255) * light) << 16) |
                            ((uint)(((pixel >> 8) & 255) * light) << 8) | (uint)((pixel & 255) * light);
                    if (pixel >= 0xff000000) continue;

                    float dx = (x + .5f - cx) / rx;
                    float along = dx * forward + dy * depth;
                    float lateral = (dy * forward - dx * depth) * across;
                    float t = Math.Max(0, 1 - along * along - lateral * lateral);
                    float shadow = weight * t * t, paper = 0;
                    if (!contacts.IsEmpty) shadow += (1 - shadow) * contacts[x];
                    if (rim > 0 || shelter > 0)
                    {
                        float delta = distance[d] - 2.4f * scale;
                        paper = rim * Math.Clamp(1 - delta, 0, 1);
                        float close = Math.Max(0, 1 - distance[d] / (7 * scale));
                        shadow = Math.Max(shadow, (.17f * rim + .28f * shelter) * close * close);
                    }
                    if (paper == 0 && shadow == 0) continue;
                    // Destination-over in premultiplied space. Fractional
                    // coverage from the ink and whiskers survives both layers.
                    float free = 255 - (pixel >> 24);
                    float white = free * paper, dark = (free - white) * shadow;
                    pixels[index] += ((uint)(white + dark + .5f) << 24) |
                        ((uint)(white + .157f * dark + .5f) << 16) |
                        ((uint)(.988f * white + .114f * dark + .5f) << 8) |
                        (uint)(.965f * white + .153f * dark + .5f);
                }
            }
        }
        finally { image.UnlockBits(bitmapData); }
    }

    // Each sole casts a small, denser shadow only while it bears weight.
    // Overlapping paws share one patch. Keep these out of the sticker mask,
    // bounds and gesture targets, and reuse one scanline for all four feet.
    void ContactShadows(Span<float> row, float scale, int y, float weight, float rise)
    {
        row.Clear();
        float radius = 13 * scale;
        for (int i = 0; i < footCount; i++)
        {
            var (sole, pressure) = feet[i];
            float dy = (y + .5f - (sole.Y + 1 + rise) * scale) / (6 * scale);
            float height = 1 - dy * dy;
            if (height <= 0 || pressure <= 0) continue;
            float cx = sole.X * scale;
            int start = Math.Max(0, (int)(cx - radius));
            int end = Math.Min(row.Length, (int)(cx + radius) + 1);
            for (int x = start; x < end; x++)
            {
                float dx = (x + .5f - cx) / radius;
                float t = Math.Max(0, height - dx * dx);
                row[x] = Math.Max(row[x], pressure * weight * 1.35f * t * t);
            }
        }
    }

    // Two-pass chamfer distance from the union of all painted parts. Seed
    // it with fractional coverage so slowly moving curves have a stable rim.
    void Silhouette(ReadOnlySpan<uint> pixels, int size, Rectangle area)
    {
        int stride = area.Width + 2, n = stride * (area.Height + 2);
        if (distance.Length < n) distance = new float[(size + 2) * (size + 2)];
        Array.Fill(distance, 1000, 0, n);
        int i = 1 + stride;
        for (int y = area.Top; y < area.Bottom; y++, i += 2)
        {
            int src = y * size + area.Left;
            for (int x = area.Left; x < area.Right; x++, i++, src++)
            {
                uint alpha = pixels[src] >> 24;
                distance[i] = alpha > 0 ? 1 - alpha / 255f : Math.Min(
                    1 + Math.Min(distance[i - 1], distance[i - stride]),
                    1.4142f + Math.Min(distance[i - stride - 1], distance[i - stride + 1]));
            }
        }
        i = n - stride - 2;
        for (int y = area.Bottom; y > area.Top; y--, i -= 2)
            for (int x = area.Right; x > area.Left; x--, i--)
                if (distance[i] > 1)
                    distance[i] = Math.Min(distance[i], Math.Min(
                        1 + Math.Min(distance[i + 1], distance[i + stride]),
                        1.4142f + Math.Min(distance[i + stride - 1], distance[i + stride + 1])));
    }
}
