using System.Drawing.Drawing2D;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed class ActivityButton : Button
{
    private readonly Activity activity;
    private readonly string? instruction;
    private readonly int w, h;

    public ActivityButton(Activity activity, string title, int width, int height)
    {
        this.activity = activity;
        instruction = activity switch
        {
            Activity.Yarn or Activity.Football => "Drag to toss",
            Activity.Butterfly => "Hold to catch",
            Activity.Bubble => "Click to pop",
            _ => null
        };
        w = width;
        h = height;
        Text = AccessibleName = title;
        AccessibleDescription = activity == Activity.Follow
            ? "Return to following the pointer." : instruction ?? "Start on the desktop and minimize the studio.";
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, w, h);
        bool hot = Hover(this);
        bool primary = activity == Activity.Follow;
        Color fill = hot && Capture ? Mint : hot ? Color.FromArgb(233, 240, 209)
            : primary ? Lime : Color.FromArgb(248, 244, 232);
        Round(g, new(1.5f, 1.5f, w - 3, h - 3), 12, fill, hot ? Leaf : primary ? Mint : Line, hot ? 2 : 1);
        if (Focused && ShowFocusCues)
            Round(g, new(5, 5, w - 10, h - 10), 9, Color.Transparent, Pine, 1.5f);

        if (activity is Activity.TopLeft or Activity.TopRight or Activity.BottomLeft or Activity.BottomRight)
        {
            Label(g, Text, new(23, 0, w - 31, h), Ink, 14, Face.Strong, StringAlignment.Center);
            g.TranslateTransform(15, h / 2f);
            g.ScaleTransform(activity is Activity.TopLeft or Activity.BottomLeft ? -1 : 1,
                activity is Activity.TopLeft or Activity.TopRight ? -1 : 1);
            using var arrow = new Pen(Leaf, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLine(arrow, -5, -5, 5, 5);
            g.DrawLines(arrow, new Point[] { new(5, -3), new(5, 5), new(-3, 5) });
            return;
        }

        if (instruction != null)
        {
            Label(g, Text, new(0, 34, w, 22), Ink, 15, Face.Strong, StringAlignment.Center);
            Label(g, instruction, new(0, 54, w, 20), Muted, 13, Face.Body, StringAlignment.Center);
            g.TranslateTransform(w / 2f - 15, 5);
            g.ScaleTransform(.84f, .84f);
        }
        else
        {
            Label(g, Text, new(0, h - 31, w, 26), Ink, 15, Face.Strong, StringAlignment.Center);
            g.TranslateTransform(w / 2f - 18, 9);
        }
        DrawSymbol(g);
    }

    private void DrawSymbol(Graphics g)
    {
        using var ink = new SolidBrush(Pine);
        using var stroke = new Pen(Pine, 2) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var moss = new SolidBrush(Color.FromArgb(161, 196, 111));
        using var gold = new SolidBrush(Color.FromArgb(253, 187, 86));
        using var rose = new SolidBrush(Color.FromArgb(231, 126, 108));
        using var sky = new SolidBrush(Color.FromArgb(158, 214, 217));
        switch (activity)
        {
            case Activity.Follow:
                Point[] pointer = [new(7, 3), new(29, 17), new(20, 19), new(26, 30),
                    new(20, 33), new(14, 22), new(8, 29)];
                g.FillPolygon(Brushes.White, pointer);
                g.DrawPolygon(stroke, pointer);
                g.DrawLine(stroke, 19, 6, 21, 2);
                g.DrawLine(stroke, 25, 10, 29, 8);
                break;
            case Activity.Roam:
                stroke.DashStyle = DashStyle.Dot;
                g.DrawBezier(stroke, 7, 27, 35, 28, 1, 7, 29, 8);
                stroke.DashStyle = DashStyle.Solid;
                g.FillEllipse(moss, 2, 22, 10, 10);
                g.DrawEllipse(stroke, 2, 22, 10, 10);
                g.FillEllipse(gold, 24, 3, 10, 10);
                g.DrawEllipse(stroke, 24, 3, 10, 10);
                break;
            case Activity.Perch:
                Round(g, new(3, 6, 30, 24), 4, Color.White, Pine, 2);
                g.FillRectangle(sky, 5, 13, 26, 15);
                g.DrawLine(stroke, 4, 12, 32, 12);
                g.DrawLine(stroke, 19, 13, 19, 29);
                g.DrawLine(stroke, 1, 30, 35, 30);
                break;
            case Activity.Yarn:
                g.DrawBezier(stroke, 15, 28, 33, 40, 26, 21, 36, 28);
                g.FillEllipse(rose, 2, 4, 27, 27);
                g.DrawEllipse(stroke, 2, 4, 27, 27);
                stroke.Width = 1.5f;
                g.DrawBezier(stroke, 4, 23, 8, 13, 15, 10, 23, 7);
                g.DrawBezier(stroke, 7, 27, 10, 17, 17, 14, 27, 11);
                g.DrawBezier(stroke, 12, 19, 14, 21, 18, 24, 20, 30);
                g.DrawBezier(stroke, 16, 16, 20, 18, 23, 22, 24, 27);
                break;
            case Activity.Football:
                g.FillEllipse(Brushes.White, 3, 3, 30, 30);
                g.DrawEllipse(stroke, 3, 3, 30, 30);
                g.FillPolygon(ink, new Point[] { new(18, 11), new(25, 16), new(22, 23), new(14, 23), new(11, 16) });
                for (int i = 0; i < 5; i++)
                {
                    g.DrawLine(stroke, 18, 11, 18, 5);
                    g.FillEllipse(ink, 14, 3, 8, 4);
                    g.TranslateTransform(18, 18);
                    g.RotateTransform(72);
                    g.TranslateTransform(-18, -18);
                }
                break;
            case Activity.Bubble:
                g.FillEllipse(sky, 1, 9, 23, 23);
                g.DrawEllipse(stroke, 1, 9, 23, 23);
                g.FillEllipse(Brushes.MistyRose, 22, 2, 12, 12);
                g.DrawEllipse(stroke, 22, 2, 12, 12);
                using (var shine = new Pen(Color.White, 3) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(shine, 6, 14, 12, 12, 190, 65);
                g.FillEllipse(Brushes.White, 25, 5, 3, 3);
                break;
            case Activity.Butterfly:
                for (int i = 0; i < 2; i++)
                {
                    g.FillEllipse(rose, 6, 17, 12, 14);
                    g.DrawEllipse(stroke, 6, 17, 12, 14);
                    g.FillEllipse(gold, 1, 6, 16, 17);
                    g.DrawEllipse(stroke, 1, 6, 16, 17);
                    g.FillEllipse(Brushes.Ivory, 5, 10, 6, 6);
                    g.DrawLine(stroke, 18, 14, 14, 5);
                    g.TranslateTransform(36, 0);
                    g.ScaleTransform(-1, 1);
                }
                g.FillEllipse(ink, 15, 12, 6, 17);
                break;
            default:
                Point[] house = [new(5, 16), new(18, 4), new(31, 16), new(31, 31), new(5, 31)];
                g.FillPolygon(activity == Activity.Build ? gold : moss, house);
                g.DrawPolygon(stroke, house);
                g.DrawLines(stroke, new Point[] { new(1, 18), new(18, 2), new(35, 18) });
                if (activity == Activity.Home)
                    Round(g, new(14, 18, 8, 13), 2, Color.White, Pine, 2);
                else
                {
                    g.DrawLine(stroke, 12, 21, 24, 21);
                    if (activity == Activity.Build) g.DrawLine(stroke, 18, 15, 18, 27);
                }
                break;
        }
    }
}
