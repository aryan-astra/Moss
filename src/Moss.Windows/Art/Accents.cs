using System.Drawing.Drawing2D;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal static class Accents
{
    static readonly Color Ink = Color.FromArgb(66, 50, 56);
    static readonly Color Paper = Color.FromArgb(255, 251, 236);
    static readonly Color Gold = Color.FromArgb(255, 208, 82);
    static readonly Color Rose = Color.FromArgb(255, 112, 135);
    static readonly Color Mint = Color.FromArgb(110, 222, 184);

    public static void Draw(Graphics g, Preferences options, Pose pose, PointF head, PointF paw, RectangleF bounds)
    {
        if (!options.Effects) return;
        bool still = options.ReducedMotion || pose.ReducedMotion;
        float t = still ? 0 : pose.Time;
        float p = still ? .45f : pose.Progress;
        float top = Max(18, bounds.Top - 14);
        switch (pose.Action)
        {
            case Act.Left or Act.Right or Act.Both:
                Impact(g, paw, pose.Heading, pose.Action == Act.Both, p);
                break;
            case Act.Bound when !still:
                Dust(g, pose.Heading, pose.Phase);
                break;
            case Act.Purr:
                Heart(g, head, -1, p * 1.23f, 1);
                Heart(g, head, 1, p * 1.23f - .23f, .76f);
                break;
            case Act.Sleep:
                float x = Min(179, head.X + 23);
                Sleep(g, x, top + 9 + 2 * Sin(2 * t), .72f);
                Sleep(g, x + 18, Max(14, top - 6 + 3 * Sin(2 * t - .9f)), 1);
                break;
            case Act.Busy:
                for (int i = -1; i <= 1; i++)
                {
                    float lift = still ? 0 : Max(0, Sin(6 * t - 1.1f * i));
                    Dot(g, head.X + 12 * i, top - 5 * lift, 3.2f, lift > .5f ? Mint : Paper);
                }
                break;
            case Act.Tumble:
                for (int i = 0; i < 3; i++)
                {
                    float a = Tau * (pose.Direction * p + i / 3f);
                    Spark(g, 110 + 44 * Cos(a), top + 10 + 12 * Sin(a), Pulse(p) * (.87f + .22f * Sin(a)), a);
                }
                break;
            case Act.Wake:
                Spark(g, head.X + 38, top + 12, Pulse(p), .2f);
                Spark(g, head.X + 22, top, .56f * Pulse(p), -.2f);
                break;
            case Act.Dance:
                Note(g, Max(17, bounds.Left - 10), head.Y - 14, 5 * t, Mint);
                Note(g, Min(203, bounds.Right + 10), head.Y - 25, 5 * t + PI, Rose);
                break;
            case Act.Speak:
                Speak(g, head.X, Max(18, bounds.Top - 24 - 3 * Sin(PI * p)), Roster.Voice(options.Pet));
                break;
        }
    }

    // A quick pop, a short hold at full size, then a softer release.
    static float Pulse(float p) => Sin(PI / 2 * Math.Clamp(Min(p * 5, (1 - p) * 3), 0, 1));

    // Transform the path, keeping the keyline legible even on the small marks.
    static void Place(GraphicsPath path, float x, float y, float scale, float angle = 0)
    {
        float c = scale * Cos(angle), s = scale * Sin(angle);
        using var matrix = new Matrix(c, s, -s, c, x, y);
        path.Transform(matrix);
    }

    static Pen RoundPen(Color color, float width) => new(color, width)
    {
        StartCap = LineCap.Round,
        EndCap = LineCap.Round,
        LineJoin = LineJoin.Round
    };

    static void Sticker(Graphics g, GraphicsPath path, Color color)
    {
        using var edge = RoundPen(Paper, 6);
        using var line = RoundPen(Ink, 3.1f);
        using var fill = new SolidBrush(color);
        g.DrawPath(edge, path);
        g.DrawPath(line, path);
        g.FillPath(fill, path);
    }

    static void Dot(Graphics g, float x, float y, float radius, Color color)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(x - radius, y - radius, radius * 2, radius * 2);
        Sticker(g, path, color);
    }

    static void Heart(Graphics g, PointF head, int side, float p, float size)
    {
        float scale = Pulse(p) * size;
        if (scale < .15f) return;
        float x = head.X + side * (37 + 7 * Sin(PI * p));
        float y = Max(14, head.Y - 17 - 43 * p);
        using var path = new GraphicsPath();
        path.AddBezier(0, -4, 5, -13, 16, -5, 6, 3);
        path.AddBezier(6, 3, 4, 5, 2, 7, 0, 8);
        path.AddBezier(0, 8, -3, 5, -10, 1, -9, -4);
        path.AddBezier(-9, -4, -8, -9, -3, -10, 0, -4);
        path.CloseFigure();
        Place(path, x, y, scale, side * .26f);
        Sticker(g, path, Rose);
        g.FillEllipse(Brushes.MistyRose, x - 6 * scale, y - 6 * scale, 3 * scale, 3 * scale);
    }

    static void Sleep(Graphics g, float x, float y, float scale)
    {
        using var path = new GraphicsPath();
        path.AddLines(new PointF[] { new(-6, -6), new(5, -6), new(-6, 6), new(6, 6) });
        Place(path, x, y, scale, -.18f);
        using var edge = RoundPen(Paper, 6.5f * scale);
        using var line = RoundPen(Color.FromArgb(79, 76, 137), 3.6f * scale);
        g.DrawPath(edge, path);
        g.DrawPath(line, path);
    }

    static void Spark(Graphics g, float x, float y, float scale, float angle)
    {
        if (scale < .15f) return;
        using var path = new GraphicsPath();
        path.AddBezier(0, -10, 2, -3, 2, -3, 8, 0);
        path.AddBezier(8, 0, 2, 2, 2, 3, 0, 10);
        path.AddBezier(0, 10, -2, 3, -2, 2, -8, 0);
        path.AddBezier(-8, 0, -2, -3, -2, -3, 0, -10);
        path.CloseFigure();
        Place(path, x, y, scale, angle);
        Sticker(g, path, Gold);
    }

    static void Note(Graphics g, float x, float y, float beat, Color color)
    {
        using var path = new GraphicsPath();
        path.AddBezier(-2, 3, -12, 1, -12, 12, -4, 10);
        path.AddBezier(-4, 10, 3, 9, 1, 6, 1, -5);
        path.AddBezier(1, -5, 4, -4, 6, -2, 6, 0);
        path.AddBezier(6, 0, 10, -9, 1, -7, 1, -11);
        path.AddLine(1, -11, -2, -11);
        path.CloseFigure();
        Place(path, x, Max(17, y + 6 * Sin(beat)), .9f, .18f + .24f * Cos(beat));
        Sticker(g, path, color);
    }

    static void Impact(Graphics g, PointF paw, float heading, bool both, float p)
    {
        float size = Pulse((p - .13f) * 1.25f);
        if (size < .15f) return;
        using var rays = new GraphicsPath();
        for (int i = -1; i <= 1; i++)
        {
            float a = heading + i * (both ? .91f : .76f);
            float r = (both ? 14 : 10) + p * 10;
            float end = r + (i == 0 ? 10 : 7) * size;
            rays.StartFigure();
            rays.AddLine(paw.X + r * Sin(a), paw.Y + r * Cos(a), paw.X + end * Sin(a), paw.Y + end * Cos(a));
        }
        using var line = RoundPen(Ink, 5 * size);
        using var fill = RoundPen(Gold, 2.8f * size);
        g.DrawPath(line, rays);
        g.DrawPath(fill, rays);
    }

    static void Dust(Graphics g, float heading, float phase)
    {
        float x = Sin(heading), y = Cos(heading);
        for (int i = 0; i < 3; i++)
        {
            float u = (phase / Tau + i / 3f) % 1;
            float distance = 27 + 43 * u;
            // Split the trail around the silhouette when running toward the viewer.
            float side = (i - 1) * 9 + (i == 0 ? -1 : 1) * Max(0, y) * (20 + 20 * u);
            float dx = side * y - distance * x, dz = -distance * y - side * x;
            float visible = dz < 0 ? Math.Clamp((Abs(dx) - 22) / 10, 0, 1) : 1;
            float r = 3.4f * Sin(PI * u) * visible;
            if (r < .65f) continue;
            Dot(g, 110 + dx, 145 + .375f * dz - 12 * u * u, r, Paper);
        }
    }

    static void Speak(Graphics g, float x, float y, string voice)
    {
        // Outline the glyphs so they antialias cleanly on the transparent overlay.
        using var family = new FontFamily("Segoe UI");
        using var text = new GraphicsPath();
        text.AddString(voice, family, (int)FontStyle.Bold, 17, PointF.Empty, null);
        RectangleF b = text.GetBounds();
        float w = Max(28, b.Width / 2 + 13);
        x = Math.Clamp(x, w + 4, 216 - w);
        using var balloon = new GraphicsPath();
        balloon.AddArc(-w, -14, 28, 28, 90, 180);
        balloon.AddArc(w - 28, -14, 28, 28, -90, 180);
        balloon.AddBezier(6, 14, 4, 18, -1, 21, -7, 22);
        balloon.AddBezier(-7, 22, -4, 18, -4, 16, -5, 14);
        balloon.CloseFigure();
        Place(balloon, x, y, 1);
        Sticker(g, balloon, Paper);
        Place(text, x - b.Left - b.Width / 2, y - b.Top - b.Height / 2, 1);
        using var ink = new SolidBrush(Ink);
        g.FillPath(ink, text);
    }
}
