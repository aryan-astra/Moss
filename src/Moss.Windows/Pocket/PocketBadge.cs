using System.Drawing.Drawing2D;
using static System.MathF;

namespace Moss.Windows;

internal sealed class PocketBadge : IDisposable
{
    const int Ink = 0x332a39, Cream = 0xfffbec, Gold = 0xffcf53;
    readonly Pen pen = new(Color.Black) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
    readonly SolidBrush brush = new(Color.Black);
    readonly LinearGradientBrush leather = new(new PointF(0, -5), new PointF(0, 12),
        ColorOf(0xffbf69), ColorOf(0xc9653e));
    readonly GraphicsPath path = new(), digits = new();
    RectangleF bounds;
    int number;

    public void Draw(Graphics g, int count, PocketPose pose, bool reducedMotion)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        // The pet's hop is much larger than the room around this 48 px sticker.
        float scale = reducedMotion ? 1 : 1 + (pose.Scale - 1) * .45f;
        g.TranslateTransform(24, 24 - (reducedMotion ? 0 : pose.Lift * .2f));
        g.ScaleTransform(scale, scale);
        float caught = reducedMotion ? 0 : pose.Catch, send = reducedMotion ? 0 : pose.Send;
        float welcome = reducedMotion ? Round(pose.Welcome) : pose.Welcome;
        float open = Max(welcome, Max(caught, Sin(PI * send)));

        // The back and front share the same silhouette below the lip. Draw the
        // sheet between them so the leather hides it as it drops into place.
        float top = -6 - 3 * open;
        path.Reset();
        path.AddArc(-13, top, 8, 8, 180, 90);
        path.AddArc(5, top, 8, 8, 270, 90);
        path.AddArc(5, 3, 8, 8, 0, 90);
        path.AddArc(-13, 3, 8, 8, 90, 90);
        path.CloseFigure();
        g.DrawPath(Line(Cream, 4.3f), path);
        g.FillPath(Fill(0x753d36), path);
        g.DrawPath(Line(Ink, 1.6f), path);

        if (count > 0)
        {
            float drop = Min(1, (1 - caught) / .43f);
            float rise = 5 * (1 - drop * drop) - 1.4f * Min(drop, caught / .57f);
            Sheet(g, -2 * (1 - drop), -11 - rise - welcome, -6 * drop, 1);
            // Dragging out makes a copy. Keep the original in the pocket.
            if (send > .08f)
                Sheet(g, 13 * (1 - send), -11 - 6 * (1 - send), 22 * (1 - send), send);
        }
        Front(g, open);
        if (caught > 0)
        {
            float flash = Sin(PI * Min(1, caught * 1.6f));
            Spark(g, -16, -13 + 6 * caught, 3.1f * flash);
            Spark(g, 15, -16 + 5 * caught, 2.2f * flash);
        }
        if (count > 1) Count(g, Math.Min(count, 100));
        g.Restore(state);
    }

    void Sheet(Graphics g, float x, float y, float angle, float scale)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        g.ScaleTransform(scale, scale);
        path.Reset();
        path.AddArc(-9, 0, 4, 4, 180, 90);
        path.AddLine(4, 0, 9, 5);
        // Only the departing copy ever shows its bottom edge.
        float bottom = scale < 1 ? 17 : 4 - y;
        path.AddLine(9, 5, 9, bottom);
        path.AddLine(9, bottom, -9, bottom);
        path.CloseFigure();
        g.DrawPath(Line(Cream, 4), path);
        g.FillPath(Fill(Cream), path);
        g.DrawPath(Line(Ink, 1.45f), path);
        path.Reset();
        path.AddLine(4, 0, 4, 5);
        path.AddLine(4, 5, 9, 5);
        g.FillPath(Fill(0x8bd8c0), path);
        g.DrawPath(Line(Ink, 1.15f), path);
        g.DrawLine(Line(0x42736f, 1.5f), -5, 3.5f, 0, 3.5f);
        g.DrawLine(Line(0x8db0a8, 1.3f), -5, 6.5f, 2, 6.5f);
        g.Restore(state);
    }

    void Front(Graphics g, float open)
    {
        float lip = 1 + 3 * open;
        path.Reset();
        path.AddBezier(-13, -4, -5, lip, 5, lip, 13, -4);
        path.AddArc(5, 3, 8, 8, 0, 90);
        path.AddArc(-13, 3, 8, 8, 90, 90);
        path.CloseFigure();
        g.FillPath(leather, path);
        g.DrawPath(Line(Ink, 1.6f), path);
        g.DrawBezier(Line(0xffdf9b, 1.1f), -11, -.8f, -4, lip + 1.5f, 4, lip + 1.5f, 11, -.8f);
        for (int side = -1; side <= 1; side += 2)
        {
            g.DrawLine(Line(0xad5431, 1.2f), side * 10, 7.5f, side * 5, 4);
            g.DrawLine(Line(0xffcf85, .9f), side * 9, 8.3f, side * 6, 6.2f);
        }
        g.FillEllipse(Fill(0x9c492d), -3.5f, 2.2f, 7, 7);
        g.FillEllipse(Fill(Gold), -3, 1.5f, 6, 6);
        g.DrawEllipse(Line(Ink, 1.35f), -3, 1.5f, 6, 6);
        g.FillEllipse(Fill(Cream), -1.65f, 2.8f, 2.1f, 1.9f);
    }

    void Count(Graphics g, int value)
    {
        if (number != value)
        {
            using var family = new FontFamily("Segoe UI");
            digits.Reset();
            digits.AddString(value == 100 ? "99+" : value.ToString(), family, (int)FontStyle.Bold,
                value == 100 ? 10 : 11, PointF.Empty, null);
            bounds = digits.GetBounds();
            number = value;
        }
        float width = Max(13, bounds.Width + 6);
        g.TranslateTransform(19 - width / 2, value == 100 ? 12 : 11);
        path.Reset();
        path.AddArc(-width / 2, -6.5f, 13, 13, 90, 180);
        path.AddArc(width / 2 - 13, -6.5f, 13, 13, -90, 180);
        path.CloseFigure();
        g.FillPath(Fill(0x135753), path);
        g.DrawPath(Line(Cream, 1.5f), path);
        g.TranslateTransform(-bounds.Left - bounds.Width / 2, -bounds.Top - bounds.Height / 2);
        g.FillPath(Fill(Cream), digits);
    }

    void Spark(Graphics g, float x, float y, float r)
    {
        if (r < .35f) return;
        float d = r * .23f;
        path.Reset();
        path.AddBezier(x, y - r, x + d, y - d, x + d, y - d, x + r, y);
        path.AddBezier(x + r, y, x + d, y + d, x + d, y + d, x, y + r);
        path.AddBezier(x, y + r, x - d, y + d, x - d, y + d, x - r, y);
        path.AddBezier(x - r, y, x - d, y - d, x - d, y - d, x, y - r);
        g.DrawPath(Line(Cream, 2), path);
        g.DrawPath(Line(0x884225, 1), path);
        g.FillPath(Fill(Gold), path);
    }

    static Color ColorOf(int rgb) => Color.FromArgb(rgb | unchecked((int)0xff000000));

    SolidBrush Fill(int rgb)
    {
        brush.Color = ColorOf(rgb);
        return brush;
    }

    Pen Line(int rgb, float width)
    {
        pen.Color = ColorOf(rgb);
        pen.Width = width;
        return pen;
    }

    public void Dispose()
    {
        pen.Dispose();
        brush.Dispose();
        leather.Dispose();
        path.Dispose();
        digits.Dispose();
    }
}
