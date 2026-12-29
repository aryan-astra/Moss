using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

// Orthographic surface of revolution. For each screen ray the front
// intersection is z=sqrt(radius(y)^2-x^2). Store the normal, so highlights
// can track the room while the socket swings under the cord.
internal sealed class GlassBulb : IDisposable
{
    const int Detail = 3, W = 34 * Detail, H = 50 * Detail;
    const float Top = 32;
    readonly record struct Surface(int Index, Vector3 Normal, float Y, float Rim, float Band);
    readonly Surface[] shell;
    readonly Bitmap image = new(W, H, PixelFormat.Format32bppPArgb);
    readonly Bitmap coldWire = Filament(false), hotWire = Filament(true);
    int lastAngle = int.MinValue, lastHeat = -1;

    public GlassBulb()
    {
        var samples = new List<Surface>(W * H);
        for (int row = 0; row < H; row++)
        {
            float y = (row + .5f) / Detail - Top;
            float r = Radius(y);
            if (r <= 0) continue;
            float slope = (Radius(y + .09f) - Radius(y - .09f)) / .18f;
            for (int col = 0; col < W; col++)
            {
                float x = (col + .5f - W / 2) / Detail;
                if (Abs(x) >= r) continue;
                float z = Sqrt(r * r - x * x);
                var n = Vector3.Normalize(new(x, -slope * r, z));
                float band = .5f + .5f * Sin(y * 4.2f + x * .25f);
                float rim = 1 - n.Z;
                samples.Add(new(row * W + col, n, y, rim * rim, band));
            }
        }
        shell = samples.ToArray();
    }

    static float Radius(float y)
    {
        if (y is < -30 or >= 15) return 0;
        if (y < -26.6f) return 3.8f + .32f * Cos(y * 5);
        if (y < -24.9f) return 6.3f + .3f * Sin((y + 26.6f) * 1.85f);
        if (y < -19.7f) return 7.1f + .3f * Cos(y * 4.2f);
        if (y < -17) return 7.9f + .45f * Sin((y + 19.7f) * 1.16f);
        if (y >= -7) return Sqrt(225 - y * y);
        float t = (y + 17) * .1f;
        return 6.55f + t * t * (14.964f - 8.248f * t);
    }

    // Mouth-blown glass, with the filament and lead wires visible
    // through its cool interior. A pair of narrow area lights defines
    // the silhouette on dark backgrounds and a smoked rim on white ones.
    static Vector4 Glass(Vector3 n, float rim, float y, float heat)
    {
        float left = Spot((n.X + .59f) * 6.2f, (n.Y + .39f) * 3.3f);
        float right = Spot((n.X - .77f) * 11, (n.Y - .1f) * 2.7f);
        float low = Spot((n.X - .25f) * 2.5f, (n.Y - .83f) * 13);
        float reflection = Min(1, left + .86f * right + .86f * low);
        float edge = Smooth(.31f, .76f, rim);
        float fresnel = Min(1, rim * 2.25f);
        float neck = Smooth(10, 17, -y);
        var color = Vector3.Lerp(new(145, 188, 201), new(215, 250, 252), fresnel);
        color = Vector3.Lerp(color, new(62, 92, 109), neck * .48f);
        float emission = Clamp01(1 - rim * 2.2f - .35f * neck);
        color = Vector3.Lerp(color, Vector3.Lerp(new(255, 159, 35), new(255, 242, 142), emission), heat);
        color = Vector3.Lerp(color, Vector3.Lerp(new(29, 58, 73), new(202, 103, 21), heat), edge);
        color = Vector3.Lerp(color, new(255, 255, 251), reflection);
        float a = .18f + .52f * fresnel + .20f * edge + .28f * neck;
        return new(color, Min(1, a + (.84f - a) * heat + reflection * .87f));

        static float Spot(float x, float y)
        {
            float q = Max(0, 1 - x * x - y * y);
            return q * q * (3 - 2 * q);
        }
    }

    static Vector4 Socket(Vector3 n, float y, float band, float heat)
    {
        bool brass = y is >= -21 and < -17 or >= -26.6f and < -25.2f;
        float spec = Max(0, 1 - 6 * Abs(n.X + .38f));
        float light = .4f + .47f * n.Z - .23f * n.X - .23f * n.Y + .55f * spec;
        if (y is >= -25 and < -19.7f) light *= .66f + .38f * band;
        var material = brass ? new Vector3(235, 159, 65) : new Vector3(49, 78, 77);
        var c = material * light + new Vector3(87, 105, 106) * (spec * spec);
        if (y > -19.5f) c += new Vector3(58, 33, 8) * heat;
        return new(c, 1);
    }

    static float Clamp01(float v) => Math.Clamp(v, 0, 1);
    static float Smooth(float a, float b, float v)
    {
        float u = Clamp01((v - a) / (b - a));
        return u * u * (3 - 2 * u);
    }

    unsafe void Light(float tilt, float heat)
    {
        int orientation = (int)Round(tilt * 45), power = (int)Round(Clamp01(heat) * 20);
        if (lastAngle == orientation && lastHeat == power) return;
        (float sin, float cos) = SinCos(tilt);
        var data = image.LockBits(new(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var pixels = new Span<uint>((void*)data.Scan0, W * H);
            pixels.Clear();
            foreach (ref readonly var s in shell.AsSpan())
            {
                Vector3 n = s.Normal;
                n = new(n.X * cos + n.Y * sin, -n.X * sin + n.Y * cos, n.Z);
                var c = s.Y < -17 ? Socket(n, s.Y, s.Band, heat) : Glass(n, s.Rim, s.Y, heat);
                float alpha = Round(255 * c.W);
                var rgb = Vector3.Clamp(new Vector3(c.X, c.Y, c.Z), Vector3.Zero, new(255)) * (alpha / 255);
                pixels[s.Index] = (uint)alpha << 24 | (uint)rgb.X << 16 | (uint)rgb.Y << 8 | (uint)rgb.Z;
            }
        }
        finally { image.UnlockBits(data); }
        using var g = Graphics.FromImage(image);
        g.DrawImageUnscaled(heat >= .4f ? hotWire : coldWire, 0, 0);
        lastAngle = orientation;
        lastHeat = power;
    }

    static Bitmap Filament(bool lit)
    {
        var glass = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(glass);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(W / 2, Top * Detail);
        g.ScaleTransform(Detail, Detail);
        using var baseWire = new Pen(Color.FromArgb(155, 72, 70, 56), .84f);
        using var stem = new Pen(Color.FromArgb(185, 234, 251, 246), 1.25f);
        g.DrawLine(stem, 0, -16.8f, 0, -6.3f);
        for (int side = -1; side <= 1; side += 2)
            g.DrawBezier(baseWire, 1.6f * side, -16.9f, 1 * side, -7, 6.7f * side, -4, 5.6f * side, 2.1f);
        using var coil = new GraphicsPath();
        coil.AddBezier(-5.6f, 2.1f, -5.5f, 7, -2, 6, 0, 0);
        coil.AddBezier(0, 0, 2, 6, 5.5f, 7, 5.6f, 2.1f);
        using var wire = new Pen(Color.FromArgb(201, 91, 61, 26), 1.75f) { LineJoin = LineJoin.Round };
        if (lit)
        {
            wire.Color = Color.FromArgb(110, 255, 137, 13);
            wire.Width = 6;
            g.DrawPath(wire, coil);
            wire.Color = Color.FromArgb(216, 255, 192, 18);
            wire.Width = 3.4f;
        }
        g.DrawPath(wire, coil);
        wire.Color = lit ? Color.White : Color.FromArgb(255, 244, 181, 82);
        wire.Width = lit ? 1.7f : .82f;
        g.DrawPath(wire, coil);
        return glass;
    }

    public void Draw(Graphics g, Vector2 center, float tilt, float heat)
    {
        Light(tilt, heat);
        var saved = g.Save();
        g.TranslateTransform(center.X, center.Y);
        g.RotateTransform(-tilt * (180 / PI));
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(image, -17, -Top, W / (float)Detail, H / (float)Detail);
        g.Restore(saved);
    }

    public void Dispose()
    {
        image.Dispose();
        coldWire.Dispose();
        hotWire.Dispose();
    }
}
