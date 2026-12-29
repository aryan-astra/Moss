using System.Drawing.Drawing2D;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed partial class PocketPanel
{
    private enum Symbol { Copy, All, Folder, Remove, Select, Close, Drop }

    private sealed class PocketButton : Button
    {
        internal readonly Symbol Icon;
        internal bool Partial, CheckedAll, Primary;
        private int width, height;

        internal PocketButton(string name, Symbol icon)
        {
            Name = name;
            Icon = icon;
            AccessibleRole = AccessibleRole.PushButton;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        internal void Place(float scale, int x, int y, int w, int h)
        {
            width = w;
            height = h;
            SetBounds(x, y, (int)MathF.Round(w * scale), (int)MathF.Round(h * scale));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (width == 0 || height == 0) return;
            var g = e.Graphics;
            g.Clear(Paper);
            Prepare(g, ClientSize, width, height);
            bool hot = Enabled && Hover(this);
            bool filled = Primary && Enabled;
            Color ink = !Enabled ? HighContrast ? SystemColors.GrayText : Color.FromArgb(148, 160, 151)
                : filled ? OnPine : Icon == Symbol.Remove && hot && !HighContrast ? Color.FromArgb(157, 51, 42) : Pine;
            Color fill = filled ? hot && !Capture ? Leaf : Pine :
                hot ? Capture ? Mint : Icon == Symbol.Remove && !HighContrast ? Color.FromArgb(255, 235, 227) : Sage : Paper;
            if (hot || filled)
                Round(g, new(1, 1, width - 2, height - 2), 9, fill, HighContrast ? ink : default);
            if (Focused && ShowFocusCues) FocusRing(g, new(3, 3, width - 6, height - 6), 6, ink);
            float mid = height / 2f;
            if (Icon == Symbol.Select)
            {
                Checkbox(g, 14, mid, CheckedAll, Partial);
                Label(g, Text, new(30, 0, width - 30, height), ink, 12.5f, Face.Strong);
            }
            else if (Icon == Symbol.All)
            {
                Glyph(g, Symbol.Copy, 16, mid, ink);
                Label(g, "Copy all", new(30, 0, width - 31, height), ink, 12.5f, Face.Strong);
            }
            else Glyph(g, Icon, width / 2f, mid, ink);
        }
    }

    private static void Checkbox(Graphics g, float x, float y, bool check, bool partial)
    {
        bool active = check || partial;
        Round(g, new(x - 7, y - 7, 14, 14), 3.5f, active ? Pine : Paper, active ? Pine : Muted, 1.35f);
        if (check) Tick(g, x, y, OnPine);
        else if (partial) Round(g, new(x - 4, y - 1, 8, 2), 1, OnPine);
    }

    private static void Glyph(Graphics g, Symbol icon, float x, float y, Color color)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        using var pen = new Pen(color, 1.65f)
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        };
        switch (icon)
        {
            case Symbol.Drop:
                g.DrawLine(pen, 0, -8, 0, 2);
                g.DrawLines(pen, new PointF[] { new(-4, -2), new(0, 2), new(4, -2) });
                g.DrawLines(pen, new PointF[] { new(-8, 2), new(-8, 7), new(8, 7), new(8, 2) });
                break;
            case Symbol.Copy:
                using (var front = RoundPath(new(-3.5f, -3.5f, 10, 11), 2.25f)) g.DrawPath(pen, front);
                using (var back = new GraphicsPath())
                {
                    back.AddLine(-6.5f, 3, -6.5f, -5);
                    back.AddArc(-6.5f, -7, 4, 4, 180, 90);
                    back.AddLine(-4.5f, -7, 2.5f, -7);
                    g.DrawPath(pen, back);
                }
                break;
            case Symbol.Folder:
                g.DrawLines(pen, new PointF[] { new(-8, 5.5f), new(-8, -5.5f), new(-2, -5.5f),
                    new(0, -3.5f), new(8, -3.5f), new(8, 5.5f), new(-8, 5.5f) });
                g.DrawLine(pen, 0, -1.5f, 0, 3);
                g.DrawLines(pen, new PointF[] { new(-2.5f, 1), new(0, 3.2f), new(2.5f, 1) });
                break;
            case Symbol.Remove:
                g.DrawLine(pen, -7, -4, 7, -4);
                g.DrawLine(pen, -2, -7, 2, -7);
                g.DrawLines(pen, new PointF[] { new(-5.2f, -3.5f), new(-4.5f, 6.5f),
                    new(4.5f, 6.5f), new(5.2f, -3.5f) });
                g.DrawLine(pen, -1.6f, -.7f, -1.6f, 3.5f);
                g.DrawLine(pen, 1.6f, -.7f, 1.6f, 3.5f);
                break;
            case Symbol.Close:
                g.DrawLine(pen, -5, -5, 5, 5);
                g.DrawLine(pen, 5, -5, -5, 5);
                break;
        }
        g.Restore(state);
    }

    private static void PreviewArt(Graphics g, RectangleF tile, Bitmap? image, bool folder, string name)
    {
        if (image != null)
        {
            using var clip = RoundPath(tile, 7);
            var state = g.Save();
            g.SetClip(clip, CombineMode.Intersect);
            using var canvas = new SolidBrush(Linen);
            g.FillRectangle(canvas, tile);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(image, tile);
            g.Restore(state);
            return;
        }

        // A recognisable local fallback, even for missing files and offline drives.
        var origin = g.Save();
        g.TranslateTransform(tile.X, tile.Y);
        g.ScaleTransform(tile.Width / 44, tile.Height / 44);
        string type = Path.GetExtension(name).TrimStart('.');
        if (type.Length > 0 && type.Length <= 5 && type.All(char.IsAsciiLetterOrDigit))
            type = type.ToUpperInvariant();
        else type = "FILE";
        bool warm = type is "PDF" or "PPT" or "PPTX";
        var pigment = HighContrast ? Pine : warm ? Color.FromArgb(158, 65, 42) : Color.FromArgb(40, 94, 84);
        var wash = folder ? Linen : warm && !HighContrast ? Color.FromArgb(254, 237, 224) : Sage;
        Round(g, new(0, 0, 44, 44), 7, wash);
        if (folder)
        {
            Round(g, new(8, 11, 13, 9), 3, Marigold, Pine, 1.25f);
            Round(g, new(8, 15, 28, 18), 3, Marigold, Pine, 1.25f);
            Round(g, new(11, 17, 22, 10), 2, Paper, Pine, 1);
            Round(g, new(7, 19, 30, 14), 3, Marigold, Pine, 1.25f);
        }
        else
        {
            using var sheet = new GraphicsPath();
            sheet.AddPolygon(new PointF[] { new(12, 7), new(26, 7), new(32, 13), new(32, 37), new(12, 37) });
            using var white = new SolidBrush(Paper);
            using var line = new Pen(pigment, 1.4f) { LineJoin = LineJoin.Round };
            g.FillPath(white, sheet);
            g.DrawPath(line, sheet);
            g.DrawLines(line, new PointF[] { new(26, 7), new(26, 13), new(32, 13) });
            int span = type.Length > 3 ? 37 : 28;
            Round(g, new(22 - span / 2f, 18, span, 13), 3, pigment);
            Label(g, type, new(1, 18, 42, 13), Paper, 9.5f, Face.Strong, StringAlignment.Center);
        }
        g.Restore(origin);
    }
}
