using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using static System.MathF;

namespace Moss.Windows;

internal sealed class LampArt : IDisposable
{
    public const int Extent = 55, ColdExtent = 20;
    public const int MountWidth = 32, MountHeight = 10, KeeperWidth = 22;
    const float BeadSize = 3.1f;
    readonly MetalBulb bulb = new();
    readonly Pen pin = new(Color.FromArgb(90, 94, 99), 1.05f) { LineJoin = LineJoin.Round };
    readonly Pen dark = new(Color.FromArgb(20, 22, 24), .92f);
    readonly Pen gleam = new(Color.FromArgb(180, 194, 200, 205), .8f);
    readonly Pen highlight = new(Color.White, .8f);
    readonly LinearGradientBrush plate = Finish(0, MountWidth, MountHeight);
    readonly LinearGradientBrush keeper = Finish(PullCord.Dock.X, KeeperWidth, 5);
    readonly GraphicsPath halo = new();
    PathGradientBrush? glow;
    float lastHeat;
    readonly Bitmap bead = Bead();
    Bitmap? displayBead;
    public BallChain Chain { get; } = new();

    public void Draw(Graphics g, PullCord cord, float heat, bool hover,
        float top = float.NegativeInfinity, float bottom = float.PositiveInfinity, bool sliding = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var p = cord.Center;
        if (heat > 0 && p.Y + Extent >= top && p.Y - Extent <= bottom)
            Aura(g, cord.Lens, heat);
        Chain.Update(cord);
        DrawChain(g, top, bottom);
        if (top < MountHeight + 2)
        {
            Mount(g, 0, MountWidth, MountHeight, sliding || cord.NearOutlet);
            Mount(g, PullCord.Dock.X, KeeperWidth, 5, cord.Held && cord.NearMagnet);
        }
        if (p.Y + ColdExtent >= top && p.Y - ColdExtent <= bottom)
            bulb.Draw(g, p, cord.Tilt, heat, hover);
    }

    void Aura(Graphics g, Vector2 source, float heat)
    {
        if (glow == null)
        {
            const float r = Extent - 6;
            halo.AddEllipse(-r, -r, r * 2, r * 2);
            glow = new PathGradientBrush(halo);
        }
        if (lastHeat != heat)
        {
            var amber = Color.FromArgb(255, 163, 72);
            glow.InterpolationColors = new ColorBlend
            {
                Positions = [0, .3f, .59f, .84f, 1],
                Colors = [Color.FromArgb(0, amber), Color.FromArgb((int)(10 * heat), amber),
                    Color.FromArgb((int)(30 * heat), amber), Color.FromArgb((int)(96 * heat), 255, 194, 115),
                    Color.FromArgb((int)(213 * heat), 255, 238, 186)]
            };
            lastHeat = heat;
        }
        var saved = g.Save();
        g.TranslateTransform(source.X, source.Y);
        g.FillPath(glow, halo);
        g.Restore(saved);
    }

    static unsafe Bitmap Bead()
    {
        const int size = 24;
        var image = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        var data = image.LockBits(new(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var pixels = new Span<uint>((void*)data.Scan0, size * size);
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (2 * (i % size) + 1f) / size - 1;
                float y = (2 * (i / size) + 1f) / size - 1;
                float z2 = 1 - x * x - y * y;
                if (z2 <= 0) { pixels[i] = 0; continue; }
                var steel = MetalBulb.Steel(new(x, y, Sqrt(z2)));
                float glint = Max(0, 1 - 7 * ((x + .32f) * (x + .32f) + (y + .48f) * (y + .48f)));
                pixels[i] = MetalBulb.Pixel(new(steel * (.55f + .45f * Min(1, z2 * 4)) + new Vector3(glint * 120), 1));
            }
        }
        finally { image.UnlockBits(data); }
        return image;
    }

    void DrawChain(Graphics g, float top, float bottom)
    {
        var rope = Chain.Pins;
        int first = 1, last = rope.Length - 1;
        while (first <= last && Outside(rope[first], rope[first - 1])) first++;
        while (last >= first && Outside(rope[last], rope[last - 1])) last--;
        if (first > last) return;
        var saved = g.Save();
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawLines(pin, MemoryMarshal.Cast<Vector2, PointF>(rope[(first - 1)..(last + 1)]));
        // Pre-filter one sphere for the current display. Hundreds of beads
        // can then be placed with sub-pixel accuracy using a single sample.
        using var transform = g.Transform;
        int size = Math.Clamp((int)Ceiling(BeadSize * transform.MatrixElements.M11), 3, bead.Width);
        if (displayBead?.Width != size)
        {
            displayBead?.Dispose();
            displayBead = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using var down = Graphics.FromImage(displayBead);
            down.PixelOffsetMode = PixelOffsetMode.Half;
            down.InterpolationMode = InterpolationMode.HighQualityBilinear;
            down.DrawImage(bead, 0, 0, size, size);
        }
        g.InterpolationMode = InterpolationMode.Bilinear;
        for (int i = Math.Max(1, first - 1); i <= last && i < rope.Length - 1; ++i)
        {
            var p = rope[i];
            if (p.Y < top - 3 || p.Y > bottom + 3) continue;
            g.DrawImage(displayBead, p.X - BeadSize / 2, p.Y - BeadSize / 2, BeadSize, BeadSize);
        }
        g.Restore(saved);

        bool Outside(Vector2 a, Vector2 b) => Min(a.Y, b.Y) > bottom + 3 || Max(a.Y, b.Y) < top - 3;
    }

    // Both fittings stay fixed in local coordinates across monitor changes.
    // Reuse their steel gradients and bevel pens throughout a swing.
    static LinearGradientBrush Finish(float x, int width, int height)
    {
        var finish = new LinearGradientBrush(new RectangleF(x - width / 2, -1, width, height + 2),
            Color.Black, Color.White, 90);
        finish.InterpolationColors = new ColorBlend
        {
            Positions = [0, .22f, .32f, .65f, .81f, 1],
            Colors = [Color.FromArgb(36, 39, 43), Color.FromArgb(167, 172, 179),
                Color.FromArgb(96, 101, 107), Color.FromArgb(47, 51, 56),
                Color.FromArgb(26, 27, 30), Color.FromArgb(83, 88, 92)]
        };
        return finish;
    }

    void Mount(Graphics g, float x, int width, int height, bool active)
    {
        float left = x - width / 2, right = x + width / 2;
        Span<PointF> profile = [new(left, -1), new(right, -1), new(right, height - 2),
            new(right - 2, height), new(left + 2, height), new(left, height - 2)];
        g.FillPolygon(height == MountHeight ? plate : keeper, profile);
        var light = active ? highlight : gleam;
        g.DrawLine(dark, left + 2, height - .5f, right - 2, height - .5f);
        g.DrawLine(light, left + 2, height - 1.6f, right - 2, height - 1.6f);
        if (height == MountHeight)
        {
            for (int dx = -6; dx <= 6; dx += 3)
            {
                g.DrawLine(dark, x + dx - .5f, 2, x + dx - .5f, 7);
                g.DrawLine(light, x + dx + .5f, 2, x + dx + .5f, 7);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = x + 12 * side;
                g.DrawArc(light, cx - 1.35f, 3.4f, 2.7f, 2.7f, 0, 160);
                g.FillEllipse(Brushes.Black, cx - 1.2f, 3.1f, 2.4f, 2.4f);
            }
        }
    }

    public void Dispose()
    {
        pin.Dispose();
        dark.Dispose();
        gleam.Dispose();
        highlight.Dispose();
        plate.Dispose();
        keeper.Dispose();
        glow?.Dispose();
        halo.Dispose();
        displayBead?.Dispose();
        bead.Dispose();
        bulb.Dispose();
    }
}
