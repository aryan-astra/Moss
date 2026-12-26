using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

// Ground at (0,0) in pet model units. Build is seekable, and at rest the
// expensive parts stay on the backing bitmap while only small details move.
internal sealed partial class CottageArt(Graphics g) : IDisposable
{
    private const int Ink = 0x442633, Oak = 0x81402d, Honey = 0xe89549, Cream = 0xffedbe;
    private readonly SolidBrush brush = new(Color.Black);
    private readonly Pen pen = new(Color.Black)
    {
        LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round
    };

    private float Progress { get; init; }
    private float Time { get; init; }
    private bool Still { get; init; }
    private bool Ambient { get; init; }

    internal static void Build(Bitmap target, Species pet, float progress, bool reducedMotion, Bitmap? foreground = null)
    {
        target.Tag = pet; // Keep the design with this cached frame, even when multiple homes are previewed.
        using (var graphics = Graphics.FromImage(target))
        {
            graphics.Clear(Color.Transparent);
            using var art = new CottageArt(graphics) { Progress = Math.Clamp(progress, 0, 1), Still = reducedMotion };
            art.PaintHome(target, pet);
        }
        if (progress < 1) return;
        HabitatFinish.Apply(target, pet, false);

        // Keep the sill in place while the pet walks in front of the empty
        // building. The second window draws only the obstruction at entry.
        using var preview = foreground == null
            ? new Bitmap(target.Width, target.Height, PixelFormat.Format32bppPArgb) : null;
        if (preview != null) Front(preview, pet);
        using var rear = Graphics.FromImage(target);
        rear.DrawImageUnscaled(foreground ?? preview!, 0, 0);
    }

    internal static void Front(Bitmap target, Species pet)
    {
        using (var graphics = Graphics.FromImage(target))
        {
            graphics.Clear(Color.Transparent);
            using var art = new CottageArt(graphics);
            art.SetView(target);
            switch (pet)
            {
                case Species.Cat: art.CushionFront(); break;
                case Species.BlackCat: art.BasketFront(); break;
                case Species.Dog: art.KennelFront(); break;
                case Species.Bean: art.ToadstoolFront(); break;
                case Species.Mouse: art.HollowFront(); break;
                case Species.Rabbit or Species.Bear or Species.Fox or Species.Panda or Species.Hedgehog:
                    art.WoodlandFront(pet);
                    break;
                case Species.Bird or Species.Finch or Species.Duck or Species.Aviator or Species.Penguin or Species.Octopus:
                    art.WatersideFront(pet);
                    break;
            }
        }
        HabitatFinish.Apply(target, pet, true);
    }

    // A short transition while stepping over the threshold. At full depth
    // the sill, blanket or leaves are completely opaque in front of the pet.
    internal static byte Occlusion(float inside)
    {
        float t = Math.Clamp((inside - .12f) / .53f, 0, 1);
        return (byte)Round(255 * t * t * (3 - 2 * t));
    }

    internal static void ComposeFront(Graphics g, Bitmap front, RectangleF bounds, float inside)
    {
        byte alpha = Occlusion(inside);
        if (alpha == 0) return;
        if (alpha == 255)
        {
            g.DrawImage(front, bounds);
            return;
        }
        using var opacity = new ImageAttributes();
        opacity.SetColorMatrix(new ColorMatrix { Matrix33 = alpha / 255f });
        g.DrawImage(front, new PointF[] { new(bounds.Left, bounds.Top), new(bounds.Right, bounds.Top),
            new(bounds.Left, bounds.Bottom) }, new RectangleF(PointF.Empty, front.Size), GraphicsUnit.Pixel, opacity);
    }

    internal static void Occupy(Bitmap target, Bitmap house, float time, bool reducedMotion)
    {
        using var graphics = Graphics.FromImage(target);
        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.DrawImageUnscaled(house, 0, 0);
        graphics.CompositingMode = CompositingMode.SourceOver;
        if (house.Tag is not Species pet) return;
        using var art = new CottageArt(graphics)
        {
            Ambient = true, Progress = 1, Still = reducedMotion, Time = reducedMotion ? 0 : time
        };
        art.PaintHome(target, pet);
    }

    private void SetView(Bitmap target)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(target.Width / 288f, target.Height / 264f);
        g.TranslateTransform(144, 244);
    }

    private void PaintHome(Bitmap target, Species pet)
    {
        SetView(target);
        if (!Ambient)
        {
            Glow(6, 2, 127, 15, 0x201224, 86);
            Glow(0, -1, 93, 12, 0x231425, 111);
        }
        switch (pet)
        {
            case Species.Cat: VelvetCushion(); break;
            case Species.BlackCat: MoonBasket(); break;
            case Species.Dog: Kennel(); break;
            case Species.Bean: Toadstool(); break;
            case Species.Mouse: TreeHollow(); break;
            case Species.Rabbit or Species.Bear or Species.Fox or Species.Panda or Species.Hedgehog:
                Woodland(pet);
                break;
            case Species.Bird or Species.Finch or Species.Duck or Species.Aviator or Species.Penguin or Species.Octopus:
                Waterside(pet);
                break;
        }
    }

    // A small, damped rebound works for both wooden joints and soft furnishings.
    private void Fit(float start, Action paint, float duration = .07f, float height = 18, float slide = 0)
    {
        if (Progress < start) return;
        float t = Min(1, (Progress - start) / duration);
        if (Still || t == 1) { paint(); return; }
        float swing = (1 - t) * (1 - t) * Cos(t * 4.8f);
        var saved = g.Save();
        g.TranslateTransform(swing * slide, -height * swing);
        paint();
        g.Restore(saved);
    }

    // Rounded surfaces share the same upper-left light as the animal.
    private void Cabochon(float x, float y, float rx, float ry, int light, int dark, int edge, float width)
    {
        using var shape = new GraphicsPath();
        shape.AddEllipse(x - rx, y - ry, 2 * rx, 2 * ry);
        using var radial = new PathGradientBrush(shape)
        {
            CenterPoint = new(x - rx * .32f, y - ry * .47f),
            CenterColor = Rgb(light),
            SurroundColors = [Rgb(dark)]
        };
        g.FillPath(radial, shape);
        if (width > 0) g.DrawPath(Stroke(edge, width), shape);
    }

    private void Hollow(float x, float y, float rx, float ry, int wall, int floor)
    {
        using var shape = new GraphicsPath();
        shape.AddEllipse(x - rx, y - ry, 2 * rx, 2 * ry);
        using var shadow = new PathGradientBrush(shape)
        {
            CenterPoint = new(x + .16f * rx, y + .59f * ry),
            CenterColor = Rgb(floor),
            SurroundColors = [Rgb(wall)]
        };
        g.FillPath(shadow, shape);
        g.DrawArc(Stroke(0x190e21, 4, 92), x - rx, y - ry, 2 * rx, 2 * ry, 182, 146);
    }

    private void Poly(int color, int edge, float width, params PointF[] points)
    {
        g.FillPolygon(Fill(color), points);
        if (width > 0) g.DrawPolygon(Stroke(edge, width), points);
    }

    private void Glow(float x, float y, float rx, float ry, int color, int opacity = 100)
    {
        for (int i = 1; i <= 6; i++)
            Oval(x, y, rx * i / 6, ry * i / 6, color, alpha: opacity / 6);
    }

    private void Star(float x, float y, float radius, int color, int alpha = 255)
    {
        float r = radius * .24f;
        g.FillPolygon(Fill(color, alpha), new PointF[]
        {
            new(x, y - radius), new(x + r, y - r), new(x + radius * .8f, y), new(x + r, y + r),
            new(x, y + radius), new(x - r, y + r), new(x - radius * .8f, y), new(x - r, y - r)
        });
    }

    private void Beam(float x, float y, float width, float height)
    {
        Block(x, y, width, height, 3, Oak, Ink, 3);
        Line(Honey, 2.2f, x + 3, y + 3, x + width - 4, y + 3);
        for (int i = 0; i < 2; i++)
            Oval(x + (i == 0 ? 6 : width - 6), y + height * .58f, 2, 2, 0xffcf7b, Ink, 1.5f);
    }

    private void Leaf(float x, float y, float toX, float toY, float size, int color)
    {
        float length = Sqrt((toX - x) * (toX - x) + (toY - y) * (toY - y));
        float dx = (toY - y) * size / length, dy = (x - toX) * size / length;
        using var leaf = new GraphicsPath();
        leaf.AddBezier(x, y, x + dx, y + dy, toX + dx, toY + dy, toX, toY);
        leaf.AddBezier(toX, toY, toX - dx, toY - dy, x - dx, y - dy, x, y);
        Paint(leaf, color);
    }

    private static Color Rgb(int rgb, int alpha = 255) => Color.FromArgb((alpha << 24) | rgb);
    private SolidBrush Fill(int rgb, int alpha = 255) { brush.Color = Rgb(rgb, alpha); return brush; }
    private Pen Stroke(int rgb, float width, int alpha = 255)
    {
        pen.Color = Rgb(rgb, alpha);
        pen.Width = width;
        return pen;
    }

    private void Line(int color, float width, float x, float y, float x1, float y1, int alpha = 255) =>
        g.DrawLine(Stroke(color, width, alpha), x, y, x1, y1);

    private void Oval(float x, float y, float rx, float ry, int color, int outline = 0, float width = 0, int alpha = 255)
    {
        var rect = new RectangleF(x - rx, y - ry, rx * 2, ry * 2);
        g.FillEllipse(Fill(color, alpha), rect);
        if (width > 0) g.DrawEllipse(Stroke(outline, width), rect);
    }

    private void Block(float x, float y, float w, float h, float radius, int color, int edge = 0, float width = 0)
    {
        float d = Min(Min(w, h), 2 * radius);
        using var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        Paint(path, color, edge, width);
    }

    private void Paint(GraphicsPath path, int color, int edge = 0, float width = 0)
    {
        g.FillPath(Fill(color), path);
        if (width > 0) g.DrawPath(Stroke(edge, width), path);
    }

    private void Wash(GraphicsPath shape, int light, int dark, int edge = Ink, float width = 3)
    {
        using var gradient = new LinearGradientBrush(shape.GetBounds(), Rgb(light), Rgb(dark), 90);
        g.FillPath(gradient, shape);
        if (width > 0) g.DrawPath(Stroke(edge, width), shape);
    }

    public void Dispose()
    {
        pen.Dispose();
        brush.Dispose();
    }
}
