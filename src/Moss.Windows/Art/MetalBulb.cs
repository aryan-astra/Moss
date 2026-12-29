using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

// A turned stainless shell, a recessed diffuser and a grooved cable stop.
// Sample the surface of revolution once. Rotate the normals with the bob
// so the reflections stay in the room as the metal moves beneath them.
internal sealed class MetalBulb : IDisposable
{
    const int Detail = 5, W = 22 * Detail, H = 30 * Detail;
    const float Top = 19;
    readonly record struct Surface(int Index, Vector3 Normal, float Y, float Grain);
    readonly Surface[] shell;
    readonly Bitmap image = new(W, H, PixelFormat.Format32bppPArgb);
    int lastAngle = int.MinValue, lastHeat = -1;
    bool lastHover;

    public MetalBulb()
    {
        var samples = new List<Surface>(W * H);
        for (int row = 0; row < H; row++)
        {
            float y = (row + .5f) / Detail - Top;
            float r = Radius(y);
            if (r <= 0) continue;
            float slope = (Radius(y + .07f) - Radius(y - .07f)) / .14f;
            for (int col = 0; col < W; col++)
            {
                float x = (col + .5f - W / 2) / Detail;
                if (Abs(x) >= r) continue;
                float z = Sqrt(r * r - x * x);
                var n = Vector3.Normalize(new(x, -slope * r, z));
                float grain = 3.5f * Sin(row * 13.21f + x * .31f) + 1.5f * Cos(x * 8 + y * 13);
                samples.Add(new(row * W + col, n, y, grain));
            }
        }
        shell = samples.ToArray();
    }

    static float Radius(float y)
    {
        const float r = PullCord.Radius;
        if (y < -PullCord.Socket || y >= r) return 0;
        if (y < -14.7f) return 1.7f;
        if (y < -13.6f) return 3.1f;
        if (y < -9.6f) return 3.55f + .21f * Cos((y + 9.6f) * 4.7f);
        if (y < -8.1f) return 4.4f + .28f * Cos((y + 8.85f) * PI);
        float sphere = Sqrt(r * r - y * y);
        if (y is >= .7f and < 1.4f) return sphere - .45f;
        return sphere;
    }

    static float Smooth(float a, float b, float v)
    {
        float u = float.ClampNative((v - a) / (b - a), 0, 1);
        return u * u * (3 - 2 * u);
    }

    static float Strip(float x, float width) => 1 - Smooth(.28f * width, width, Abs(x));

    // A cool skylight with a dark horizon, two vertical light panels and
    // a fine edge reflection. All three also appear in the chain beads.
    internal static Vector3 Steel(Vector3 n, float grain = 0)
    {
        float horizon = n.Y + .09f * n.X;
        float sky = 1 - Smooth(-.28f, .06f, horizon);
        float floor = Strip(horizon - .68f, .44f);
        float level = 29 + 157 * sky - 83 * Smooth(.45f, .97f, -horizon) + 83 * floor;
        level -= 57 * sky * Strip(n.X - .32f, .37f);
        level += 122 * Strip(n.X + .41f + .18f * n.Y, .19f) * Smooth(.5f, -.13f, n.Y);
        level += 81 * Strip(n.X - .78f, .094f) + 76 * Strip(n.Y - .72f, .11f);
        level += 94 * Strip(n.Z - .28f, .18f);
        level = (level + grain) * (.38f + .62f * Smooth(0, .24f, n.Z));
        return new(level * .96f, level, level * 1.036f + 1);
    }

    static Vector4 Shade(Vector3 n, float y, float grain, float heat, bool hover)
    {
        var silver = Steel(n, grain);
        if (y < -8.1f)
        {
            float lathe = 33 + 66 * n.Z + 120 * Strip(n.X + .36f, .25f) + 80 * Strip(n.X - .71f, .23f);
            float groove = y is > -13.6f and < -9.6f ? .64f + .33f * Cos((y + 9.6f) * 4.7f) : .97f;
            return new((silver * .4f + new Vector3(lathe * .59f)) * groove, 1);
        }
        if (y < .7f)
        {
            var spill = new Vector3(77, 35, 9) * (heat * Smooth(-4, .7f, y));
            return new(silver + spill + new Vector3(hover ? 16 : 0), 1);
        }
        if (y < 1.4f) return new(Vector3.Lerp(new(16, 18, 20), new(255, 183, 99), heat), 1);
        if (y < 2.3f) return new(silver * .8f + new Vector3(55, 46, 31), 1);

        // The smoked lower hemisphere stays partly transmissive when cold.
        // A narrow reflected strip remains visible even as the diffuser lights.
        float edge = 1 - Smooth(.05f, .6f, n.Z);
        float reflection = Strip(n.X + .56f + .24f * n.Y, .145f) * Smooth(.93f, .2f, Abs(n.Y));
        var glass = new Vector3(28, 32, 40) + silver * .35f + new Vector3(84, 94, 103) * edge;
        var warm = Vector3.Lerp(new(255, 149, 53), new(255, 249, 211), .17f + .83f * n.Z);
        var color = Vector3.Lerp(glass, warm, heat);
        color = Vector3.Lerp(color, new(249, 252, 253), .82f * reflection + (hover ? .08f : 0));
        float alpha = float.MinNative(1, .66f + .34f * edge + .34f * heat + .4f * reflection);
        return new(color, alpha);
    }

    internal static uint Pixel(Vector4 c)
    {
        float alpha = Round(255 * c.W);
        var rgb = Vector3.ClampNative(new(c.X, c.Y, c.Z), Vector3.Zero, new(255)) * (alpha / 255);
        return (uint)alpha << 24 | (uint)rgb.X << 16 | (uint)rgb.Y << 8 | (uint)rgb.Z;
    }

    unsafe void Light(float tilt, float heat, bool hover)
    {
        int orientation = (int)Round(tilt * 64), power = (int)Round(heat * 32);
        if (lastAngle == orientation && lastHeat == power && lastHover == hover) return;
        (float sin, float cos) = SinCos(orientation / 64f);
        var data = image.LockBits(new(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var pixels = new Span<uint>((void*)data.Scan0, W * H);
            pixels.Clear();
            foreach (ref readonly var s in shell.AsSpan())
            {
                Vector3 n = s.Normal;
                n = new(n.X * cos + n.Y * sin, -n.X * sin + n.Y * cos, n.Z);
                pixels[s.Index] = Pixel(Shade(n, s.Y, s.Grain, power / 32f, hover));
            }
        }
        finally { image.UnlockBits(data); }
        lastAngle = orientation;
        lastHeat = power;
        lastHover = hover;
    }

    public void Draw(Graphics g, Vector2 center, float tilt, float heat, bool hover)
    {
        Light(tilt, heat, hover);
        var saved = g.Save();
        g.TranslateTransform(center.X, center.Y);
        g.RotateTransform(-tilt * (180 / PI));
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(image, -W / (2f * Detail), -Top, W / (float)Detail, H / (float)Detail);
        g.Restore(saved);
    }

    public void Dispose() => image.Dispose();
}
