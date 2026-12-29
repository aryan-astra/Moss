using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

// The two cameras share a premultiplied frame and projected anatomy. Light
// the presentation copy so a moving bulb never bakes into the cached pose.
internal readonly record struct LampLight(Vector2 Source, float Heat, float Dpi)
{
    float Radius => 260 * Dpi;

    public bool Reaches(Rectangle bounds)
    {
        if (Heat <= 0 || Dpi <= 0 || bounds.Width <= 0 || bounds.Height <= 0) return false;
        float x = Source.X - Math.Clamp(Source.X, bounds.Left, bounds.Right);
        float y = Source.Y - Math.Clamp(Source.Y, bounds.Top, bounds.Bottom);
        return x * x + y * y < Radius * Radius;
    }

    public void Apply(Span<uint> pixels, Size size, Point topLeft, Rectangle head, Rectangle silhouette)
    {
        var frame = new Rectangle(topLeft, size);
        if (!Reaches(frame)) return;
        if (silhouette.IsEmpty) silhouette = frame;

        // Include the optional paper outline, which sits beyond the measured
        // anatomy. Both renderers use a 220-unit square at any display scale.
        float scale = size.Width / 220f;
        int pad = (int)Ceiling(3 * scale) + 1;
        var area = Rectangle.Intersect(frame, Rectangle.Inflate(silhouette, pad, pad));
        if (!Reaches(area)) return;
        area.Offset(-topLeft.X, -topLeft.Y);
        var lamp = Source - new Vector2(topLeft.X + .5f, topLeft.Y + .5f);
        int left = Math.Max(area.Left, (int)Floor(lamp.X - Radius));
        int right = Math.Min(area.Right, (int)Ceiling(lamp.X + Radius));
        int top = Math.Max(area.Top, (int)Floor(lamp.Y - Radius));
        int bottom = Math.Min(area.Bottom, (int)Ceiling(lamp.Y + Radius));

        // Round the head separately, shifting the torso away from the head
        // as the animal turns in profile. Blend across the neck.
        Vector2 Center(Rectangle b) => new(b.X - topLeft.X + (b.Width - 1) * .5f,
            b.Y - topLeft.Y + (b.Height - 1) * .5f);
        var body = Center(silhouette);
        bool hasHead = head.Width > 0 && head.Height > 0;
        var face = hasHead ? Center(head) : body;
        body += .25f * (body - face);
        var torsoScale = new Vector2(2f / silhouette.Width, 2f / silhouette.Height);
        var faceScale = hasHead ? new Vector2(2f / head.Width, 2f / head.Height) : torsoScale;

        // Put the diffuser slightly in front of the drawing so crossing the
        // light source is continuous, even at its exact pixel center.
        float depth = 36 * Dpi;
        float invRadius2 = 1 / (Radius * Radius);
        int near = Math.Max(1, (int)Round(1.5f * scale));
        int far = Math.Max(near + 1, (int)Round(4.5f * scale));
        for (int y = top; y < bottom; y++)
        for (int x = left; x < right; x++)
        {
            int index = y * size.Width + x;
            uint pixel = pixels[index];
            // GroundShadow and the soft contact under the sticker never
            // exceed .43 coverage. Leave them and empty space untouched.
            float alpha = pixel >> 24;
            if (alpha <= 112) continue;
            var p = new Vector2(x, y);
            var delta = lamp - p;
            float d2 = delta.LengthSquared(), u = d2 * invRadius2;
            if (u >= 1) continue;
            var light = Vector3.Normalize(new(delta, depth));
            float power = Heat * (1 - u) * (1 - u) / (1 + 5 * u);
            power *= (.84f - .16f * light.Y) * Min(1, (alpha - 112) / 80);

            var cheek = (p - face) * faceScale;
            float blend = Math.Clamp((1.4f - cheek.LengthSquared()) * 1.25f, 0, 1);
            var slope = Vector2.Lerp((p - body) * torsoScale, cheek, blend * blend * (3 - 2 * blend));
            var normal = Vector3.Normalize(new(slope, Max(.18f, 1 - .76f * slope.LengthSquared())));
            float facing = Vector3.Dot(normal, light);
            float diffuse = power * (.06f + .94f * Max(0, .2f + .8f * facing));

            // A soft reflection follows the half-vector between the lamp and
            // the viewer. The alpha samples pick out lit ears, paws and fur.
            float h = Max(0, facing + normal.Z);
            float shine = h * h / (2 + 2 * light.Z);
            shine *= shine;
            shine *= shine;
            shine *= shine;
            int sx = delta.X < 0 ? -1 : 1, sy = delta.Y < 0 ? -1 : 1;
            float rim = power * Min(1,
                Abs(light.X) * Edge(pixels, size, x, y, sx, 0, near, far) +
                Abs(light.Y) * Edge(pixels, size, x, y, 0, sy, near, far));
            float glint = .16f * power * shine + .32f * rim;

            // Retain dark markings under the amber reflection. On white fur
            // the warm shift comes from blue attenuation as red saturates.
            float r = (pixel >> 16) & 255, g = (pixel >> 8) & 255, b = pixel & 255;
            r += (alpha - r) * ((.19f + .32f * r / alpha) * diffuse + glint);
            g += (alpha - g) * ((.1f + .16f * g / alpha) * diffuse + .68f * glint)
                - g * (.036f * diffuse + .04f * rim);
            b += (alpha - b) * (.03f * diffuse + .3f * glint) - b * (.18f * diffuse + .08f * rim);
            pixels[index] = pixel & 0xff000000 | (uint)(r + .5f) << 16 | (uint)(g + .5f) << 8 | (uint)(b + .5f);
        }
    }

    // Read only alpha so the result is independent of traversal order.
    static float Edge(ReadOnlySpan<uint> pixels, Size size, int x, int y, int dx, int dy, int near, int far)
    {
        static uint Alpha(ReadOnlySpan<uint> pixels, Size size, int x, int y) =>
            (uint)x < size.Width && (uint)y < size.Height ? pixels[y * size.Width + x] >> 24 : 0;
        uint a = Alpha(pixels, size, x + dx * near, y + dy * near);
        uint b = Alpha(pixels, size, x + dx * far, y + dy * far);
        return 1 - (2 * a + b) / (3 * 255f);
    }
}
