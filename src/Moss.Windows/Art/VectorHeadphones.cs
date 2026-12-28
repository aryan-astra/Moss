using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

// Keep the accessory on its own transparent layer. Its antialiased coverage
// is also the media target, including where a cup overlaps the pet's fur.
internal sealed class VectorHeadphones : IDisposable
{
    Bitmap? layer;
    readonly BitmapData bitmapData = new();
    readonly SolidBrush brush = new(Color.Black);
    readonly Pen pen = new(Color.Black) { StartCap = LineCap.Round, EndCap = LineCap.Round };

    public RectangleF Draw(Bitmap frame, PointF head, RectangleF headBounds, Pose pose, HeadsetMask mask,
        float? headTurn = null)
    {
        int size = frame.Width;
        if (layer?.Width != size)
        {
            layer?.Dispose();
            layer = new(size, size, PixelFormat.Format32bppPArgb);
        }
        float scale = size / 220f;
        using (var g = Graphics.FromImage(layer))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(head.X, head.Y);
            if (!pose.ReducedMotion && pose.Action is Act.Roll or Act.Tumble)
                g.RotateTransform((pose.Direction < 0 ? -180 : 180) * (1 - Cos(PI * pose.Progress)));

            // Draw the near cup on the left and reflect for a left-facing pet.
            float turn = headTurn ?? Sin(pose.Heading);
            float beat = pose.ReducedMotion || !float.IsFinite(pose.Beat) ? 0 : Math.Clamp(pose.Beat, 0, 1);
            g.ScaleTransform(headBounds.Width / (turn < 0 ? -48 : 48), headBounds.Height / 42);
            Paint(g, Abs(turn), beat, scale * headBounds.Width / 48);
        }
        var bounds = Resolve(layer, mask);
        if (bounds.IsEmpty) return RectangleF.Empty;
        using var output = Graphics.FromImage(frame);
        output.DrawImageUnscaled(layer, 0, 0);
        return RectangleF.FromLTRB(bounds.Left / scale, bounds.Top / scale, bounds.Right / scale, bounds.Bottom / scale);
    }

    void Paint(Graphics g, float turn, float beat, float pixelsPerUnit)
    {
        const int ink = 0x202038, gold = 0xffc466;
        // As the head turns, the far cushion disappears behind the cheek,
        // then the far end of the band slips out of sight behind the crown.
        float near = 26 - 17 * turn * turn;
        float far = Max(0, 1 - 1.8f * turn);
        float sweep = 68 * Math.Clamp((1 - turn) * 2.25f, 0, 1);
        // Near a profile view the far arc can collapse to a single GDI+
        // point and DrawArc fails. The round cap covers the last quarter pixel.
        bool showFarArc = sweep * (PI / 180) * 22 * pixelsPerUnit >= .25f;
        float crown = -4 * turn;
        float radius = near + crown;
        var light = Color.FromArgb(129 + (int)(126 * beat), 231 + (int)(13 * beat), 199 - (int)(23 * beat));

        void Arc(int color, float width, float y)
        {
            Stroke(color, width);
            g.DrawArc(pen, crown - radius, y, 2 * radius, 44, 202, 68);
            if (showFarArc)
                g.DrawArc(pen, 2 * crown - 26, y, 2 * (26 - crown), 44, 270, sweep);
        }

        Arc(ink, 5.8f, -22);
        Arc(0x218e88, 3.2f, -22.25f);
        Arc(0x8cebd6, 1.15f, -23);

        void Cup(float x, float width, float side, float visible = 1)
        {
            // Retract the far cup into its hinge. Squeezing only the width
            // leaves a full-height clickable sliver across the cheek.
            var state = g.Save();
            g.TranslateTransform(x - side * 1.5f, -8.5f);
            g.ScaleTransform(visible, visible);
            Stroke(ink, 4.3f);
            g.DrawLine(pen, 0, 0, side * 1.5f, 4.5f);
            Stroke(gold, 2.2f);
            g.DrawLine(pen, 0, 0, side * 1.5f, 4.5f);

            g.TranslateTransform(side * 1.5f, 10.3f);
            g.RotateTransform(7 * side);
            g.ScaleTransform(side * width, 1);

            void Oval(int color, float cx, float cy, float rx, float ry)
            {
                brush.Color = Color.FromArgb(color | unchecked((int)0xff000000));
                g.FillEllipse(brush, cx - rx, cy - ry, 2 * rx, 2 * ry);
            }

            // A padded seam, enamel shell and brass bezel around the display.
            Oval(ink, -1, 0, 10.7f, 10.8f);
            Oval(0x494463, -2, -.3f, 8.3f, 9);
            Oval(ink, 1, 0, 9.5f, 10.4f);
            Oval(0x197571, 1, 0, 8.1f, 9);
            Oval(0x46c8b4, 1, -1, 8, 7.9f);
            Oval(gold, 1.8f, 0, 6.35f, 7.05f);
            Oval(0x163642, 1.8f, 0, 5.15f, 5.85f);
            Oval(0xcaffef, -2.1f, -6.4f, 1.65f, .8f);
            pen.Color = light;
            pen.Width = 1.65f;
            for (int k = -1; k <= 1; k++)
            {
                float h = k == 0 ? 2.35f + 1.6f * beat : .7f + (k < 0 ? 1.65f : 1.1f) * beat;
                float u = 1.8f + 2.85f * k;
                g.DrawLine(pen, u, -h, u, h);
            }
            g.Restore(state);
        }

        if (far > .07f) Cup(26, .62f, 1, far);
        Cup(-near, .62f + .38f * turn, -1);
    }

    void Stroke(int rgb, float width)
    {
        pen.Color = Color.FromArgb(rgb | unchecked((int)0xff000000));
        pen.Width = width;
    }

    unsafe Rectangle Resolve(Bitmap image, HeadsetMask mask)
    {
        int size = image.Width;
        image.LockBits(new(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb, bitmapData);
        try
        {
            var pixels = new ReadOnlySpan<uint>((void*)bitmapData.Scan0, size * size);
            var area = VectorCanvas.Measure(pixels, size);
            var hits = mask.Resize(area.Width, area.Height);
            int i = 0;
            for (int y = area.Top; y < area.Bottom; y++)
                foreach (uint pixel in pixels.Slice(y * size + area.Left, area.Width))
                    hits[i++] = (pixel >> 24) != 0;
            return area;
        }
        finally { image.UnlockBits(bitmapData); }
    }

    public void Dispose()
    {
        layer?.Dispose();
        brush.Dispose();
        pen.Dispose();
    }
}
