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
    int width, samples, normalRadius;
    float scale, shelter, normalScale;
    float[] depth = [], shade = [], distance = [];
    int[] paint = [];
    readonly BitmapData bitmapData = new();
    int left, top, right, bottom;
    int shadowLeft, shadowTop, shadowRight, shadowBottom;
    Vector3 headRadii;
    public RectangleF Bounds => RectangleF.FromLTRB(left / scale, top / scale, (right + 1) / scale, (bottom + 1) / scale);
    public RectangleF HeadBounds { get; private set; }
    public static PointF Project(Vector3 p) => new(110 + p.X, 145 + Dot(p, Down));

    public void Begin(int size, float inside = 0)
    {
        layer = 0;
        softness = 0;
        coatAlpha = 255;
        stretch = One;
        HeadBounds = RectangleF.Empty;
        shelter = float.IsFinite(inside) ? Math.Clamp(inside, 0, 1) : 0;
        // Resolve whiskers and glints at desktop size through 200% DPI.
        // Larger previews already have enough pixels to downsample in the UI.
        samples = size <= 286 ? 2 : 1;
        width = size * samples;
        scale = width / 220f;
        normalRadius = Math.Max(1, (int)(4.6f * scale + .5f));
        normalScale = .5f * scale / normalRadius;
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
        ground = default;
        shadowRadius = 0;
        left = top = shadowLeft = shadowTop = width;
        right = bottom = shadowRight = shadowBottom = 0;
    }

    void Oval(Vector3 center, Vector3 radii, Quaternion rotation, int color, Mark mark = Mark.None)
    {
        color |= layer;
        if (mark == Mark.None) color = PlainSurface(color, Max(radii.X, radii.Y));
        var amount = StretchAt(center.Y);
        center = Deform(center, amount);
        var inv = Quaternion.Conjugate(rotation);
        var x = Transform(Right, inv);
        // The projected extents use the forward scale, while the rays
        // return to local coat space through its inverse.
        var y = Transform(Down / amount, inv);
        var z = Transform(Toward / amount, inv) / radii;
        var p = Project(center);
        float rx = (x * radii).Length() * amount.X;
        float ry = ((amount == One ? y : Transform(Down * amount, inv)) * radii).Length();
        // Project the cranium before rasterization. Its radii already include
        // the soft bodies' squash, and the view axes account for head turns.
        if (mark is Mark.Head or Mark.PlainHead or Mark.Hood)
        {
            headRadii = radii;
            HeadBounds = new(p.X - rx, p.Y - ry, 2 * rx, 2 * ry);
        }
        int x0 = Math.Max(1, (int)((p.X - rx) * scale)), x1 = Math.Min(width - 2, (int)((p.X + rx) * scale));
        int y0 = Math.Max(1, (int)((p.Y - ry) * scale)), y1 = Math.Min(width - 2, (int)((p.Y + ry) * scale));
        float bias = Dot(center, Toward);
        float invZZ = 1 / Dot(z, z);
        x /= radii * amount.X;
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
        color = PlainSurface(color | layer, Max(start, end));
        if (stretch != One)
        {
            var from = StretchAt(a.Y);
            var to = StretchAt(b.Y);
            a = Deform(a, from);
            b = Deform(b, to);
            start *= from.X;
            end *= to.X;
        }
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

    GroundShadow ground;
    float shadowRadius;
    void Shadow(Vector3 center, float radius, float opacity)
    {
        // Only low parts can shift the contact. The silhouette of the
        // whole body supplies the width and direction of the cast light.
        shadowRadius = Max(shadowRadius, radius);
        float pressure = 2 * opacity * Math.Clamp((22 - center.Y) / 16, 0, 1);
        if (pressure > 0) ground.Plant(Project(new(center.X, 0, center.Z)), pressure);
    }

    void DrawShadow(bool outline)
    {
        if (shadowRadius == 0) return;
        var body = Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        var footprint = ground.Project(depth, Far, width, body, shelter, deepShadow: true, feline: Feline,
            outlined: outline);
        var area = Rectangle.Intersect(footprint.Area, new(0, 0, width, width));
        shadowLeft = area.Left;
        shadowTop = area.Top;
        shadowRight = area.Right - 1;
        shadowBottom = area.Bottom - 1;
        for (int y = shadowTop; y <= shadowBottom; y++)
            for (int x = shadowLeft; x <= shadowRight; x++)
                shade[y * width + x] = footprint.Opacity(x + .5f, y + .5f);
    }

    // Round only the inner corners where two tapered parts meet. Compute
    // coverage before extending the skin, so the fill cannot spread each
    // time the same pose is rendered at a different resolution.
    void JoinSkin()
    {
        int radius = Math.Max(2, (int)(3.6f * scale + .5f));
        int span = 2 * radius + 1;
        int startX = Math.Max(radius + 1, left), endX = Math.Min(width - radius - 2, right);
        int startY = Math.Max(radius + 1, top), endY = Math.Min(width - radius - 2, bottom);
        if (startX > endX || startY > endY) return;
        if (distance.Length < width * width) distance = new float[width * width];
        for (int y = startY - radius; y <= endY + radius; y++)
        {
            int i = y * width + startX, count = 0;
            for (int k = -radius; k < radius; k++)
                if (depth[i + k] != Far) count++;
            for (int x = startX; x <= endX; x++, i++)
            {
                if (depth[i + radius] != Far) count++;
                distance[i] = count;
                if (depth[i - radius] != Far) count--;
            }
        }
        int threshold = (int)(span * span * .475f);
        for (int x = startX; x <= endX; x++)
        {
            int i = startY * width + x;
            float count = 0;
            for (int j = -radius; j < radius; j++) count += distance[i + j * width];
            for (int y = startY; y <= endY; y++, i += width)
            {
                count += distance[i + radius * width];
                if (count > threshold && depth[i] == Far)
                {
                    // Copy the nearest visible surface, leaving the eye,
                    // enamel details and the headset mask untouched.
                    for (int k = 1; k <= radius; k++)
                    {
                        int j = depth[i - k] > depth[i + k] ? i - k : i + k;
                        if (depth[i - k * width] > depth[j]) j = i - k * width;
                        if (depth[i + k * width] > depth[j]) j = i + k * width;
                        if (depth[j] == Far) continue;
                        if ((paint[j] & (Shine | HeadsetPart | Enamel)) == 0)
                        {
                            depth[i] = depth[j];
                            paint[i] = paint[j];
                        }
                        break;
                    }
                }
                count -= distance[i - radius * width];
            }
        }
    }

    // Two-pass chamfer field unites overlapping parts into a single sticker.
    // The sentinel and every distance derived from it are finite.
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
                distance[i] = depth[i] != Far ? 0 : float.MinNative(
                    1 + float.MinNative(distance[i - 1], distance[i - width]),
                    1.4142f + float.MinNative(distance[i - width - 1], distance[i - width + 1]));
        }
        for (int row = d; row >= c; row--)
        {
            int i = row * width + b;
            for (int col = b; col >= a; col--, i--)
                if (distance[i] > 0)
                    distance[i] = float.MinNative(distance[i], float.MinNative(
                        1 + float.MinNative(distance[i + 1], distance[i + width]),
                        1.4142f + float.MinNative(distance[i + width + 1], distance[i + width - 1])));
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

    // A broad normal through adjoining coat surfaces softens a shoulder
    // or cheek. At a true occlusion, such as a tail behind an ear, keep
    // the one-sided derivative from the visible part of the coat.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    float SoftSlope(float local, float back, float front, float extent)
    {
        if (Abs(back) > 14 || Abs(front) > 14) return local;
        float blend = .84f * float.ClampNative(1 - Abs(front - back) / 28, 0, 1);
        return local + blend * ((front + back) * extent - local);
    }

    int Light(int i, float d, int c, float softness)
    {
        c &= ~(HeadsetPart | Solid);
        if ((c & Shine) != 0) return c & 0xffffff;
        float dx = Slope(i, 1, d) * scale, dy = Slope(i, width, d) * scale;
        float occlusion = 0;
        bool smooth = !anime && (c & Enamel) == 0;
        if (smooth)
        {
            int r = normalRadius, up = r * width;
            if (i > up + r && i < width * width - up - r)
            {
                float l = d - depth[i - r], h = depth[i + r] - d;
                float t = d - depth[i - up], b = depth[i + up] - d;
                dx = SoftSlope(dx, l, h, normalScale);
                dy = SoftSlope(dy, t, b, normalScale);
                occlusion = float.MinNative(.068f, (float.MaxNative(0, -t - 4) + .6f * float.MaxNative(0, -l - 5)
                    + .25f * float.MaxNative(0, h - 5) + .2f * float.MaxNative(0, b - 5)) * .003f);
            }
        }
        float nz = 1 / Sqrt(1 + dx * dx + dy * dy);
        float light = (.37f * dx + .64f * dy + .68f) * nz;
        float rim = 1 - nz;
        float edge = rim * rim;
        // Use the same curved surface for a soft rim and a smaller, brighter
        // reflection. A turned cheek carries its highlight through the light.
        float gloss = 0;
        if (softness > 0)
        {
            float spot = float.MaxNative(0, (light - .91f) * 11);
            gloss = softness * (.115f * edge + .25f * spot * spot);
        }
        if (anime)
        {
            int cel = CelShade(i, d, c, light, nz);
            return gloss > 0 ? Blend(cel, 0xfff9e5, gloss) : cel;
        }
        float value = .864f + .156f * light - occlusion;
        float sheen = float.MaxNative(0, (light - .76f) * 4.16f);
        float specular = edge * 7 + 5 * sheen;
        if ((c & Enamel) != 0)
        {
            value = .9f + light * .1f;
            specular *= .36f;
        }
        else
        {
            if (pet == Species.Octopus) specular += 17 * sheen * sheen * sheen;
            if ((c & 0xff00) < 0x4200) specular *= .58f;
            specular += gloss * 180;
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
                   (int)((c & 255) * (.89f * value + .11f) + specular * .88f + edge * 2));
    }

    uint Pixel(int i, bool outline)
    {
        float d = depth[i];
        if (d != Far)
        {
            int color = paint[i];
            float amount = (color & Detail) == 0 ? softness : 0;
            uint lit = (uint)Light(i, d, color, amount);
            return amount > 0 ? Transmit(lit) : 0xff000000u | lit;
        }
        float cast = shade[i];
        float opacity = cast;
        float paper = 0;
        if (outline)
        {
            float delta = distance[i] - 2.45f * scale;
            paper = (1 - shelter) * float.ClampNative(1 - delta, 0, 1);
            opacity = float.MaxNative(opacity, .22f * (1 - shelter) * float.ClampNative(1 - delta / (scale * 2.8f), 0, 1));
        }
        if (shelter > 0)
        {
            // Replace the paper rim with soft contact against the recess.
            float close = float.ClampNative(1 - distance[i] / (scale * 7), 0, 1);
            opacity = float.MaxNative(opacity, .28f * shelter * close * close);
        }
        if (paper + opacity == 0) return 0;
        opacity *= 1 - paper;
        float floor = cast * (1 - paper);
        float edge = opacity - floor;
        int alpha = (int)(255 * (opacity + paper));
        return (uint)((alpha << 24) | Rgb((int)(255 * paper + 40 * edge + GroundShadow.FloorRed * floor),
            (int)(252 * paper + 29 * edge + GroundShadow.FloorGreen * floor),
            (int)(241 * paper + 39 * edge + GroundShadow.FloorBlue * floor)));
    }

    public unsafe void Finish(Bitmap target, bool outline)
    {
        if (shelter == 1) outline = false;
        DrawShadow(outline);
        if (!anime) JoinSkin();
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
