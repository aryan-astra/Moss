using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal readonly record struct ToyPose(Activity Kind, float Time, float Rotation, int Side,
    float Flight, float Celebration, float Height, bool ReducedMotion, bool Effects,
    bool Held = false, float Hover = 0, PointF[]? Strand = null);

internal sealed partial class ToyArt : IDisposable
{
    static readonly Color Ink = Color.FromArgb(51, 42, 57);
    static readonly Color Paper = Color.FromArgb(255, 251, 236);
    static readonly Color Gold = Color.FromArgb(255, 201, 63);
    static readonly Color Rose = Color.FromArgb(255, 112, 135);
    static readonly Color Mint = Color.FromArgb(110, 222, 184);
    static readonly Color Azure = Color.FromArgb(99, 198, 246);
    Overlay? sprite, net;
    Bitmap? frame;
    int netSide, score;

    public void Draw(Vector2 center, float dpi, ToyPose pose)
    {
        int half = (int)Ceiling((pose.Kind == Activity.Yarn ? YarnStrand.Reach + 8 : 44) * dpi);
        if (frame?.Width != 2 * half)
        {
            frame?.Dispose();
            frame = new Bitmap(2 * half, 2 * half, PixelFormat.Format32bppPArgb);
        }
        using (var g = Graphics.FromImage(frame))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(half, half);
            g.ScaleTransform(dpi, dpi);
            Paint(g, pose);
        }
        sprite ??= new Overlay();
        sprite.Show(frame, new((int)Round(center.X) - half, (int)Round(center.Y) - half), 255);
    }

    // A second, tiny window for the net avoids repainting all the pixels
    // between it and the ball. Windows retains the image until a goal.
    public void Goal(Rectangle area, float dpi, int side, int goals)
    {
        if (netSide == side && score == goals) return;
        netSide = side;
        score = goals;
        int w = (int)Ceiling(70 * dpi), h = (int)Ceiling(86 * dpi);
        using var image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(image))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (side < 0) g.TranslateTransform(w, 0);
            g.ScaleTransform(side * dpi, dpi);
            PaintGoal(g, goals);
        }
        net ??= new Overlay();
        net.Show(image, new(side < 0 ? area.Left : area.Right - w, area.Bottom - h), 255);
    }

    public void Hide()
    {
        sprite?.Hide();
        net?.Hide();
        netSide = 0;
        frame?.Dispose();
        frame = null;
    }

    public void Dispose()
    {
        Hide();
        sprite?.Dispose();
        net?.Dispose();
    }

    internal static void Paint(Graphics g, ToyPose pose)
    {
        float t = pose.ReducedMotion ? 0 : pose.Time;
        float focus = pose.ReducedMotion ? 1 : pose.Held ? 1.12f : 1 + .07f * Min(1, pose.Hover * 5);
        switch (pose.Kind)
        {
            case Activity.Yarn:
                Yarn(g, pose, focus);
                break;
            case Activity.Football:
                g.ScaleTransform(focus, focus);
                Football(g, pose.Rotation, pose.Held ? 25 : pose.Height);
                if (pose.Celebration > 0 && pose.Effects && !pose.ReducedMotion)
                    Burst(g, 1 - pose.Celebration / 1.25f, true);
                break;
            case Activity.Bubble:
                if (pose.Celebration <= 0) Bubble(g, t, pose.Effects);
                else if (pose.Effects && !pose.ReducedMotion) Burst(g, 1 - pose.Celebration / .48f, false);
                break;
            case Activity.Butterfly:
                Butterfly(g, pose, t);
                break;
        }
    }

    static Pen Line(Color color, float width) => new(color, width)
    {
        StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
    };

    static void Yarn(Graphics g, ToyPose pose, float focus)
    {
        using var edge = Line(Paper, 4.4f);
        using var ink = Line(Color.FromArgb(84, 49, 40), 2.85f);
        using var gold = Line(Color.FromArgb(255, 181, 47), 1.55f);
        if (pose.Strand is { Length: > 2 } threadPoints)
        {
            using var path = new GraphicsPath();
            path.AddCurve(threadPoints, .48f);
            g.DrawPath(edge, path);
            g.DrawPath(ink, path);
            g.DrawPath(gold, path);
            // Short oblique highlights follow the twist as the thread bends.
            using var fiber = Line(Color.FromArgb(255, 229, 146), .67f);
            for (int i = 3; i < threadPoints.Length; i++)
            {
                Vector2 a = new(threadPoints[i - 1].X, threadPoints[i - 1].Y);
                Vector2 b = new(threadPoints[i].X, threadPoints[i].Y);
                var d = (b - a) * .16f;
                var across = new Vector2(-d.Y, d.X);
                var mid = (a + b) / 2;
                g.DrawLine(fiber, mid.X - d.X + across.X, mid.Y - d.Y + across.Y,
                    mid.X + d.X - across.X, mid.Y + d.Y - across.Y);
                if (i == threadPoints.Length - 1)
                    for (int j = -1; j <= 1; ++j)
                    {
                        var tip = b + (j == 0 ? 3 : 2) * d + j * 1.6f * across;
                        g.DrawLine(fiber, b.X, b.Y, tip.X, tip.Y);
                    }
            }
        }
        if (!pose.Held)
        {
            using var shadow = new SolidBrush(Color.FromArgb(48, Ink));
            g.FillEllipse(shadow, -14, 9, 31, 9);
        }
        g.ScaleTransform(focus, focus);

        var ball = new RectangleF(-14, -14, 28, 28);
        using var wool = new LinearGradientBrush(ball, Color.FromArgb(255, 228, 118),
            Color.FromArgb(236, 125, 25), 60);
        edge.Width = 5.5f;
        g.DrawEllipse(edge, ball);
        g.FillEllipse(wool, ball);
        using var circle = new GraphicsPath();
        circle.AddEllipse(ball);
        g.SetClip(circle);
        g.RotateTransform(-24 + pose.Rotation * (180 / PI));
        using var thread = new Pen(wool, 3.6f);
        using var groove = new Pen(Color.FromArgb(186, 93, 23), 1.15f);
        using var sheen = new Pen(Color.FromArgb(255, 231, 138), 1.15f);
        // Each winding covers the ends of the threads beneath it.
        for (int i = 0; i < 3; ++i)
        {
            g.RotateTransform(120);
            for (int j = -1; j < 4; ++j)
            {
                float y = 3.6f * j + (i == 2 ? 5 : 0);
                g.DrawBezier(thread, -19, y + 7, -12, y - 3, 1, y - 3, 19, y + 6);
                g.DrawBezier(groove, -19, y + 5, -12, y - 5, 1, y - 5, 19, y + 4);
                g.DrawBezier(sheen, -19, y + 6, -12, y - 4, 1, y - 4, 19, y + 5);
            }
        }
        g.ResetClip();
        ink.Width = 1.6f;
        g.DrawEllipse(ink, ball);
        gold.Width = .76f;
        for (int i = 0; i < 15; ++i)
        {
            g.RotateTransform(24);
            float y = 2.5f * Sin(i * 8);
            g.DrawBezier(gold, 13.5f, 0, 15.4f, y, 15.7f, y + 1.5f, 14, y + 2.4f);
        }
    }

    static void Football(Graphics g, float angle, float height)
    {
        if (height < 20)
        {
            using var shadow = new SolidBrush(Color.FromArgb((int)(68 * (1 - height / 20)), Ink));
            g.FillEllipse(shadow, -13, 10 + height, 26, 5);
        }
        var ball = new RectangleF(-12, -12, 24, 24);
        using var edge = Line(Paper, 5.6f);
        using var ink = Line(Ink, 1.45f);
        using var dark = new SolidBrush(Ink);
        using var leather = new LinearGradientBrush(ball, Color.White, Color.FromArgb(184, 206, 226), 72);
        g.DrawEllipse(edge, ball);
        g.FillEllipse(leather, ball);
        var state = g.Save();
        g.RotateTransform(angle * 180 / PI);
        PointF[] patch = [new(0, -5), new(4.76f, -1.55f), new(2.94f, 4.05f),
            new(-2.94f, 4.05f), new(-4.76f, -1.55f)];
        PointF[] outer = [new(-3.8f, -10.6f), new(0, -8), new(3.8f, -10.6f), new(0, -12)];
        for (int i = 0; i < 5; ++i)
        {
            g.DrawLine(ink, 0, -4, 0, -9);
            g.FillPolygon(dark, outer);
            g.RotateTransform(72);
        }
        g.FillPolygon(dark, patch);
        g.Restore(state);
        using var globe = new GraphicsPath();
        globe.AddEllipse(ball);
        using var shading = new PathGradientBrush(globe)
        {
            CenterPoint = new(-4, -5),
            CenterColor = Color.FromArgb(62, Color.White),
            SurroundColors = [Color.FromArgb(79, 21, 31, 64)]
        };
        g.FillEllipse(shading, ball);
        g.DrawEllipse(ink, ball);
        using var shine = Line(Color.FromArgb(140, Color.White), 2);
        g.DrawArc(shine, -9, -9, 18, 18, 215, 27);
    }

    internal static void PaintGoal(Graphics g, int goals)
    {
        using var edge = Line(Paper, 8);
        using var ink = Line(Ink, 5.6f);
        using var chalk = Line(Paper, 2.8f);
        using var stripe = Line(Rose, 3);
        using var turf = new SolidBrush(Mint);
        g.DrawEllipse(edge, 8, 74, 55, 7);
        g.DrawEllipse(ink, 8, 74, 55, 7);
        g.FillEllipse(turf, 8, 74, 55, 7);

        using var net = new GraphicsPath();
        net.AddPolygon(new PointF[] { new(17, 36), new(51, 36), new(61, 77), new(17, 77) });
        using var tint = new SolidBrush(Color.FromArgb(113, 40, 84, 94));
        g.FillPath(tint, net);
        using var mesh = Line(Color.FromArgb(206, Paper), 1);
        g.SetClip(net);
        for (int i = -24; i <= 100; i += 9)
        {
            g.DrawLine(mesh, i, 36, i + 41, 77);
            g.DrawLine(mesh, i, 36, i - 41, 77);
        }
        g.ResetClip();
        PointF[] posts = [new(17, 77), new(17, 36), new(51, 36), new(61, 77)];
        g.DrawLines(edge, posts);
        g.DrawLines(ink, posts);
        g.DrawLines(chalk, posts);
        for (int y = 41; y < 74; y += 12) g.DrawLine(stripe, 17, y, 17, y + 4);

        using var lit = new SolidBrush(Gold);
        using var unlit = new SolidBrush(Color.FromArgb(194, 208, 211));
        ink.Width = 2;
        edge.Width = 4.5f;
        for (int i = 0; i < 3; i++)
        {
            float x = 17 + i * 18, y = i == 1 ? 14 : 19;
            var star = new PointF[10];
            for (int j = 0; j < star.Length; j++)
            {
                float r = j % 2 == 0 ? 7.6f : 4.1f;
                star[j] = new(x + r * Sin(Tau * j / 10), y - r * Cos(Tau * j / 10));
            }
            g.DrawPolygon(edge, star);
            g.DrawPolygon(ink, star);
            g.FillPolygon(i < goals ? lit : unlit, star);
        }
    }

    static void Bubble(Graphics g, float t, bool effects)
    {
        float breathe = .044f * Sin(t * 4);
        g.ScaleTransform(1 + breathe, 1 - breathe);
        var ball = new RectangleF(-15, -15, 30, 30);
        using var film = new LinearGradientBrush(ball, Color.FromArgb(195, Azure), Color.FromArgb(193, Rose), 75)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [Color.FromArgb(205, Mint), Color.FromArgb(90, Azure), Color.FromArgb(56, Paper),
                    Color.FromArgb(166, 224, 172, 255), Color.FromArgb(215, Rose)],
                Positions = [0, .26f, .48f, .78f, 1]
            }
        };
        using var edge = Line(Paper, 5);
        using var rim = Line(Color.FromArgb(52, 100, 147), 1.6f);
        using var ray = Line(Color.White, 2.5f);
        g.DrawEllipse(edge, ball);
        g.FillEllipse(film, ball);
        g.DrawEllipse(rim, ball);
        g.DrawArc(ray, -11, -11, 22, 22, 201, 39);
        g.FillEllipse(Brushes.White, -3, -12, 3, 3);
        ray.Color = Color.FromArgb(255, 240, 151);
        g.DrawArc(ray, -12, -12, 24, 24, 43 + 12 * Sin(3 * t), 55);
        ray.Width = 1.2f;
        ray.Color = Color.FromArgb(210, 255, 157, 213);
        g.DrawArc(ray, -13, -13, 26, 26, 103 + 12 * Sin(3 * t), 39);
        ray.Color = Color.FromArgb(219, 142, 255, 243);
        g.DrawArc(ray, -12, -12, 24, 24, -28 + 14 * Cos(3 * t), 52);
        if (effects) Spark(g, 10, -10, 4.1f + Sin(t * 5), Color.White);
    }

    static void Spark(Graphics g, float x, float y, float r, Color color)
    {
        float q = r * .28f;
        PointF[] points = [new(x, y - r), new(x + q, y - q), new(x + r, y), new(x + q, y + q),
            new(x, y + r), new(x - q, y + q), new(x - r, y), new(x - q, y - q)];
        using var key = Line(Color.FromArgb(color.A, 46, 97, 138), 1.6f);
        using var fill = new SolidBrush(color);
        g.DrawPolygon(key, points);
        g.FillPolygon(fill, points);
    }

    static void Burst(Graphics g, float p, bool goal)
    {
        float radius = 15 + 21 * (1 - (1 - p) * (1 - p));
        int alpha = (int)(255 * Min(1, 2 * (1 - p)));
        if (!goal && p < .34f)
        {
            using var film = Line(Color.FromArgb((int)(225 * (1 - p / .34f)), Color.White), 2 - 4 * p);
            g.DrawEllipse(film, -radius, -radius, 2 * radius, 2 * radius);
        }
        for (int i = 0; i < 10; i++)
        {
            float a = Tau * i / 10 + .36f * p;
            float x = radius * Cos(a), y = radius * Sin(a);
            if (goal) y = y * .65f - 11 + 14 * p * p;
            Color color = Color.FromArgb(alpha, (i % 4) switch { 0 => Gold, 1 => Mint, 2 => Rose, _ => Azure });
            if (!goal && i % 3 != 0)
            {
                float r = (1 - p) * (1.7f + i % 3);
                using var drop = new SolidBrush(color);
                using var rim = Line(Color.FromArgb(alpha, Color.White), .85f);
                g.FillEllipse(drop, x - r, y - r, 2 * r, 2 * r);
                g.DrawEllipse(rim, x - r, y - r, 2 * r, 2 * r);
            }
            else if (i % 2 == 0 || !goal) Spark(g, x, y, 4.3f - 2 * p, color);
            else
            {
                using var dash = Line(color, 2.7f);
                g.DrawLine(dash, x, y, x - 5 * Cos(a), y - 5 * Sin(a));
            }
        }
    }
}
