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
            Activity.Yarn or Activity.Football or Activity.VillainBall => "Drag to toss",
            Activity.Butterfly => "Hold to catch",
            Activity.Bubble => "Click to pop",
            _ => null
        };
        w = width;
        h = height;
        Text = AccessibleName = title;
        AccessibleDescription = activity == Activity.Follow
            ? "Return to following the pointer." : instruction == null
                ? "Start on the desktop and minimize the studio." : $"{Roster.Label(activity)}. {instruction}.";
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, w, h);
        bool hot = Hover(this);
        bool corner = activity is Activity.TopLeft or Activity.TopRight or Activity.BottomLeft or Activity.BottomRight;
        bool pressed = hot && Capture;
        Color fill = pressed ? Mint : hot ? Sage : activity == Activity.Follow ? Marigold
            : corner || instruction != null ? Paper : Linen;
        float radius = corner ? 10 : 12;
        var card = new RectangleF(1.5f, 1.5f, w - 3, h - 5);
        if (!pressed && !HighContrast)
            Round(g, new(card.X, card.Y + 2, card.Width, card.Height), radius, Line);
        if (pressed) g.TranslateTransform(0, 2);
        Round(g, card, radius, fill, hot ? Leaf : Line, hot ? 2 : 1);
        if (Focused && ShowFocusCues) FocusRing(g, new(5, 5, w - 10, h - 12), radius - 3, Pine);

        if (corner)
        {
            Label(g, Text, new(22, 0, w - 28, h - 2), Ink, 14, Face.Strong, StringAlignment.Center);
            g.TranslateTransform(15, h / 2f - 1);
            g.ScaleTransform(activity is Activity.TopLeft or Activity.BottomLeft ? -1 : 1,
                activity is Activity.TopLeft or Activity.TopRight ? -1 : 1);
            using var arrow = new Pen(Leaf, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLine(arrow, -5, -5, 5, 5);
            g.DrawLines(arrow, new Point[] { new(5, -3), new(5, 5), new(-3, 5) });
            return;
        }

        if (instruction != null)
        {
            Label(g, Text, new(2, 46, w - 4, 22), Ink, 15, Face.Strong, StringAlignment.Center);
            Label(g, instruction, new(2, 66, w - 4, 20), Muted, 13, Face.Body, StringAlignment.Center);
            DrawToy(g);
            return;
        }
        Label(g, Text, new(0, h - 33, w, 26), Ink, 15, Face.Strong, StringAlignment.Center);
        g.TranslateTransform(w / 2f - 18, 8);
        DrawSymbol(g);
    }

    // Use the desktop artist directly so the gallery shows the same toy.
    private void DrawToy(Graphics g)
    {
        var state = g.Save();
        g.TranslateTransform(w / 2f, 26);
        float zoom = activity switch
        {
            Activity.Football => 1.3f,
            Activity.Butterfly => .88f,
            Activity.VillainBall => .9f,
            _ => 1.05f
        };
        g.ScaleTransform(zoom, zoom);
        PointF[]? thread = activity == Activity.Yarn ? [new(3, 9), new(17, 13), new(21, 8), new(25, 10)] : null;
        ToyArt.Paint(g, new(activity, 0, 0, 1, 0, 0, 0, true, false, Strand: thread));
        g.Restore(state);
    }

    private void DrawSymbol(Graphics g)
    {
        using var stroke = new Pen(Pine, 2) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var moss = new SolidBrush(Color.FromArgb(161, 196, 111));
        using var gold = new SolidBrush(Color.FromArgb(253, 187, 86));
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
