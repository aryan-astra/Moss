using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;
using Moss.Core;
using static System.MathF;
using static System.Numerics.Vector3;

namespace Moss.Windows;

// Orthographic depth buffer. A ray through an oriented ellipsoid has a
// quadratic solution, so curved parts need neither meshes nor a GPU context.
internal sealed partial class Canvas3D
{
    const float SinView = Choreography.ModelDepth;
    static readonly float CosView = Sqrt(1 - SinView * SinView);
    static readonly Vector3 Right = UnitX;
    static readonly Vector3 Down = new(0, -CosView, SinView);
    static readonly Vector3 Toward = new(0, SinView, CosView);
    const float Far = -10000;
    const int Enamel = 1 << 24;
    const int Shine = 2 << 24;
    const int HeadsetPart = 4 << 24;
    int layer;
    int width, samples;
    float scale, shelter;
    float[] depth = [], shade = [], distance = [];
    int[] paint = [];
    readonly BitmapData bitmapData = new();
    int left, top, right, bottom;
    int shadowLeft, shadowTop, shadowRight, shadowBottom;
    public RectangleF Bounds => RectangleF.FromLTRB(left / scale, top / scale, right / scale, bottom / scale);
    public RectangleF HeadBounds { get; private set; }
    public static PointF Project(Vector3 p) => new(110 + p.X, 145 + Dot(p, Down));

    public void Begin(int size, float inside = 0)
    {
        layer = 0;
        HeadBounds = RectangleF.Empty;
        shelter = float.IsFinite(inside) ? Math.Clamp(inside, 0, 1) : 0;
        // Resolve whiskers and glints at desktop size through 200% DPI.
        // Larger previews already have enough pixels to downsample in the UI.
        samples = size <= 264 ? 2 : 1;
        width = size * samples;
        scale = width / 220f;
        int n = width * width;
        // Moving between displays or settling into the cottage can change
        // the scale every frame. Keep capacity and clear only active pixels.
        if (depth.Length < n)
        {
            depth = new float[n];
            paint = new int[n];
            shade = new float[n];
        }
        Array.Fill(depth, Far, 0, n);
        Array.Clear(shade, 0, n);
        left = top = shadowLeft = shadowTop = width;
        right = bottom = shadowRight = shadowBottom = 0;
    }

    void Oval(Vector3 center, Vector3 radii, Quaternion rotation, int color, Mark mark = Mark.None)
    {
        color |= layer;
        var inv = Quaternion.Conjugate(rotation);
        var x = Transform(Right, inv);
        var y = Transform(Down, inv);
        var z = Transform(Toward, inv) / radii;
        var p = Project(center);
        float rx = (x * radii).Length(), ry = (y * radii).Length();
        // Project the cranium before rasterization. Its radii already include
        // the soft bodies' squash, and the view axes account for head turns.
        if (mark is Mark.Head or Mark.PlainHead or Mark.Hood)
            HeadBounds = new(p.X - rx, p.Y - ry, 2 * rx, 2 * ry);
        int x0 = Math.Max(1, (int)((p.X - rx) * scale)), x1 = Math.Min(width - 2, (int)((p.X + rx) * scale));
        int y0 = Math.Max(1, (int)((p.Y - ry) * scale)), y1 = Math.Min(width - 2, (int)((p.Y + ry) * scale));
        float bias = Dot(center, Toward);
        float invZZ = 1 / Dot(z, z);
        x /= radii;
        y /= radii;
        var step = x / scale;
        for (int row = y0; row <= y1; row++)
        {
            var q = x * ((x0 + .5f) / scale - p.X) + y * ((row + .5f) / scale - p.Y);
            int i = row * width + x0;
            for (int col = x0; col <= x1; col++, i++, q += step)
            {
                float mid = -Dot(q, z) * invZZ;
                float gap = mid * mid + (1 - Dot(q, q)) * invZZ;
                if (gap <= 0) continue;
                float near = mid + Sqrt(gap);
                float d = bias + near;
                if (depth[i] >= d) continue;
                depth[i] = d;
                paint[i] = mark == Mark.None ? color : Pattern(q + z * near, color, mark);
                left = Math.Min(left, col);
                right = Math.Max(right, col);
                top = Math.Min(top, row);
                bottom = Math.Max(bottom, row);
            }
        }
    }

    // A tapered capsule is the envelope of spheres along a line. Solve for
    // the nearest surface on the continuous side, or either rounded end.
    void Stroke(Vector3 a, Vector3 b, float start, float end, int color)
    {
        color |= layer;
        PointF p = Project(a), q = Project(b);
        int x0 = Math.Max(1, (int)(Math.Min(p.X - start, q.X - end) * scale));
        int x1 = Math.Min(width - 2, (int)(Math.Max(p.X + start, q.X + end) * scale));
        int y0 = Math.Max(1, (int)(Math.Min(p.Y - start, q.Y - end) * scale));
        int y1 = Math.Min(width - 2, (int)(Math.Max(p.Y + start, q.Y + end) * scale));
        float bias = Dot(a, Toward), vx = q.X - p.X, vy = q.Y - p.Y, vz = Dot(b - a, Toward);
        float dr = end - start;
        float planar = vx * vx + vy * vy - dr * dr, total = planar + vz * vz;
        float step = 1 / scale;
        for (int row = y0; row <= y1; row++)
        {
            float y = (row + .5f) * step - p.Y, x = (x0 + .5f) * step - p.X;
            int i = row * width + x0;
            for (int col = x0; col <= x1; col++, i++, x += step)
            {
                float h = start * start - x * x - y * y;
                float k = vx * x + vy * y + dr * start;
                float det = k * k + h * planar;
                float z;
                if (planar > .0001f && det > 0)
                {
                    float u = k + vz * Sqrt(det / total);
                    if (u >= 0 && u <= planar)
                        z = (k * vz + Sqrt(det * total)) / planar;
                    else if (u < 0 && h > 0) z = Sqrt(h);
                    else if (u > planar && h + 2 * k - planar > 0) z = vz + Sqrt(h + 2 * k - planar);
                    else continue;
                }
                else
                {
                    float h2 = h + 2 * k - planar;
                    if (h <= 0 && h2 <= 0) continue;
                    z = Math.Max(h > 0 ? Sqrt(h) : Far, h2 > 0 ? vz + Sqrt(h2) : Far);
                }
                if (bias + z <= depth[i]) continue;
                depth[i] = bias + z;
                paint[i] = color;
                left = Math.Min(left, col);
                right = Math.Max(right, col);
                top = Math.Min(top, row);
                bottom = Math.Max(bottom, row);
            }
        }
    }

    float shadowWeight, shadowRise;
    void Shadow(Vector3 center, float radius, float opacity)
    {
        opacity *= shadowWeight;
        if (opacity < .001f) return;
        var p = Project(new(center.X + center.Y * .095f, 0, center.Z - center.Y * .1f));
        // Keep the penumbra on the ground through takeoff. On long leaps
        // it disperses before the pet leaves the landing surface behind.
        p.Y += shadowRise;
        float rx = radius + Abs(center.Y) * .27f, ry = rx * .43f;
        int x0 = Math.Max(0, (int)((p.X - rx) * scale)), x1 = Math.Min(width - 1, (int)((p.X + rx) * scale));
        int y0 = Math.Max(0, (int)((p.Y - ry) * scale)), y1 = Math.Min(width - 1, (int)((p.Y + ry) * scale));
        float density = opacity / (1 + Math.Max(0, center.Y - 7) * .035f);
        shadowLeft = Math.Min(shadowLeft, x0);
        shadowTop = Math.Min(shadowTop, y0);
        shadowRight = Math.Max(shadowRight, x1);
        shadowBottom = Math.Max(shadowBottom, y1);
        for (int y = y0; y <= y1; y++)
        {
            float dy = ((y + .5f) / scale - p.Y) / ry;
            for (int x = x0; x <= x1; x++)
            {
                float dx = ((x + .5f) / scale - p.X) / rx;
                float t = Math.Max(0, 1 - dx * dx - dy * dy);
                shade[y * width + x] += density * t * t * t;
            }
        }
    }

    // Two-pass chamfer field unites overlapping parts into a single sticker.
    void Silhouette(int padding)
    {
        int a = Math.Max(1, left - padding), b = Math.Min(width - 2, right + padding);
        int c = Math.Max(1, top - padding), d = Math.Min(width - 2, bottom + padding);
        int n = width * width;
        if (distance.Length < n) distance = new float[n];
        Array.Fill(distance, 1000, 0, n);
        for (int row = c; row <= d; row++)
        {
            int i = row * width + a;
            for (int col = a; col <= b; col++, i++)
                distance[i] = depth[i] != Far ? 0 : Math.Min(
                    1 + Math.Min(distance[i - 1], distance[i - width]),
                    1.4142f + Math.Min(distance[i - width - 1], distance[i - width + 1]));
        }
        for (int row = d; row >= c; row--)
        {
            int i = row * width + b;
            for (int col = b; col >= a; col--, i--)
                if (distance[i] > 0)
                    distance[i] = Math.Min(distance[i], Math.Min(
                        1 + Math.Min(distance[i + 1], distance[i + width]),
                        1.4142f + Math.Min(distance[i + width + 1], distance[i + width - 1])));
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Rgb(int r, int g, int b) => (Math.Min(255, r) << 16) | (Math.Min(255, g) << 8) | Math.Min(255, b);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Blend(int c, int d, float u)
    {
        int t = (int)(Math.Clamp(u, 0, 1) * 256);
        int rb = (c & 0xff00ff) * (256 - t) + (d & 0xff00ff) * t;
        int g = (c & 0xff00) * (256 - t) + (d & 0xff00) * t;
        return ((rb >> 8) & 0xff00ff) | ((g >> 8) & 0xff00);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    float Slope(int i, int step, float d)
    {
        float a = d - depth[i - step], b = depth[i + step] - d;
        // Prefer the continuous side at a depth discontinuity.
        if (Abs(a - b) > 2.3f) return Abs(a) < Abs(b) ? a : b;
        return (a + b) * .5f;
    }

    int Light(int i, float d)
    {
        int c = paint[i] & ~HeadsetPart;
        if ((c & Shine) != 0) return c & 0xffffff;
        float dx = Slope(i, 1, d) * scale, dy = Slope(i, width, d) * scale;
        float nz = 1 / Sqrt(1 + dx * dx + dy * dy);
        float light = (.37f * dx + .64f * dy + .68f) * nz;
        if (anime) return CelShade(i, d, c, light, nz);
        float rim = 1 - nz;
        float value = .81f + .25f * light;
        float edge = rim * rim;
        // A broad warm key on fur, a smaller wet highlight on skin.
        // The blue fill keeps the near leg readable against dark coats.
        float sheen = Max(0, (light - .72f) * 3.57f);
        float specular = edge * 20 + 7 * sheen;
        if ((c & Enamel) != 0)
        {
            value = .9f + light * .1f;
            specular *= .36f;
        }
        else
        {
            if (pet == Species.Octopus) specular += 17 * sheen * sheen * sheen;
            if ((c & 0xff00) < 0x4200) specular += 10 * rim + 4 * nz;
            // Nearby surfaces deepen the shadow at a joint. Take a wider
            // sample toward the key light for a soft falloff under the chin.
            int t = Math.Max(1, (int)(2 * scale));
            int up = t * width;
            if (i > up * 2 + t && i < width * width - up)
            {
                float occlusion = Max(0, depth[i - up] - d - 2) + Max(0, depth[i - t] - d - 2)
                    + Max(0, depth[i + t] - d - 2) + Max(0, depth[i + up] - d - 2);
                float overhead = Max(0, depth[i - 2 * up - t] - d - 5);
                value -= Min(.16f, occlusion * .009f) + Min(.08f, overhead * .004f);
            }
            if (shelter > 0)
            {
                // The front lip shades more of the lower body than the face.
                float low = Math.Clamp((i / width / scale - 103) / 42, 0, 1);
                value *= 1 - shelter * (.045f + .12f * low);
                specular *= 1 - .3f * shelter;
            }
            if (pet == Species.Finch && (c == dye.Fur || c is CanaryGold or CanaryShade))
            {
                // Let yellow shift toward warm gold on the underside of
                // each feather. The same lighting applies to both feet.
                float gold = Max(0, 1 - value);
                return Rgb((int)((c >> 16) * (value + .65f * gold) + specular),
                    (int)(((c >> 8) & 255) * value + specular),
                    (int)((c & 255) * (value - .5f * gold) + specular));
            }
        }
        return Rgb((int)(((c >> 16) & 255) * value + specular),
                   (int)(((c >> 8) & 255) * value + specular * .91f),
                   (int)((c & 255) * (.89f * value + .11f) + specular * .88f + edge * 7));
    }

    uint Pixel(int i, bool outline)
    {
        float d = depth[i];
        if (d != Far) return 0xff000000u | (uint)Light(i, d);
        float opacity = Math.Min(.42f + .21f * shelter, shade[i]);
        float paper = 0;
        if (outline)
        {
            float delta = distance[i] - 2.45f * scale;
            paper = (1 - shelter) * Math.Clamp(1 - delta, 0, 1);
            opacity = Math.Max(opacity, .22f * (1 - shelter) * Math.Clamp(1 - delta / (scale * 2.8f), 0, 1));
        }
        if (shelter > 0)
        {
            // Replace the paper rim with soft contact against the recess.
            float close = Math.Clamp(1 - distance[i] / (scale * 7), 0, 1);
            opacity = Max(opacity, .28f * shelter * close * close);
        }
        if (paper + opacity == 0) return 0;
        opacity *= 1 - paper;
        int alpha = (int)(255 * (opacity + paper));
        return (uint)((alpha << 24) | Rgb((int)(255 * paper + 40 * opacity),
            (int)(252 * paper + 29 * opacity), (int)(241 * paper + 39 * opacity)));
    }

    public unsafe void Finish(Bitmap target, bool outline)
    {
        if (shelter == 1) outline = false;
        if (outline || shelter > 0) Silhouette((int)(7 * scale + 2));
        target.LockBits(new(0, 0, target.Width, target.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb, bitmapData);
        try
        {
            // The frame needs room for a tumble and a speech balloon, but most
            // of it is transparent. Don't run the lighting pass on that margin.
            int pad = (int)(7 * scale + 2);
            int x0 = Math.Max(0, Math.Min(shadowLeft, left - pad) / samples);
            int y0 = Math.Max(0, Math.Min(shadowTop, top - pad) / samples);
            int x1 = Math.Min(target.Width - 1, Math.Max(shadowRight, right + pad) / samples);
            int y1 = Math.Min(target.Height - 1, Math.Max(shadowBottom, bottom + pad) / samples);
            new Span<byte>((void*)bitmapData.Scan0, bitmapData.Stride * target.Height).Clear();
            for (int row = y0; row <= y1; row++)
            {
                var dst = (uint*)((byte*)bitmapData.Scan0 + row * bitmapData.Stride);
                int i = (row * width + x0) * samples;
                for (int col = x0; col <= x1; col++, i += samples)
                {
                    if (samples == 1) { dst[col] = Pixel(i, outline); continue; }
                    uint a = Pixel(i, outline), b = Pixel(i + 1, outline);
                    uint c = Pixel(i + width, outline), d = Pixel(i + width + 1, outline);
                    const uint mask = 0x00ff00ff;
                    uint rb = (a & mask) + (b & mask) + (c & mask) + (d & mask);
                    uint ag = ((a >> 8) & mask) + ((b >> 8) & mask) + ((c >> 8) & mask) + ((d >> 8) & mask);
                    dst[col] = ((rb >> 2) & mask) | (((ag >> 2) & mask) << 8);
                }
            }
        }
        finally { target.UnlockBits(bitmapData); }
    }
}
