using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal readonly record struct ToyPose(Activity Kind, float Time, float Rotation, int Side,
    float Flight, float Celebration, float Height, bool ReducedMotion, bool Effects,
    bool Held = false, float Hover = 0, PointF[]? Strand = null,
    Vector2 Velocity = default, Vector2 Impact = default, float WingOpenness = 1);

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
    int netSide, score, netBend;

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
    public void Goal(Rectangle area, float dpi, int side, int goals, float celebration)
    {
        // Only repaint while the mesh springs back. Once settled, the
        // cached overlay stays untouched until the next goal.
        float age = 1.25f - celebration;
        int bend = age < .5f ? (int)Round(10 * Sin(23 * age) * Exp(-7 * age)) : 0;
        if (netSide == side && score == goals && netBend == bend) return;
        netSide = side;
        score = goals;
        netBend = bend;
        int w = (int)Ceiling(70 * dpi), h = (int)Ceiling(86 * dpi);
        using var image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(image))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (side < 0) g.TranslateTransform(w, 0);
            g.ScaleTransform(side * dpi, dpi);
            PaintGoal(g, goals, bend);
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
        var state = g.Save();
        float t = pose.ReducedMotion ? 0 : pose.Time;
        float focus = pose.ReducedMotion ? 1 : pose.Held ? 1.12f : 1 + .07f * Min(1, pose.Hover * 5);
        if (pose.Kind is Activity.Yarn or Activity.Football)
            Shadow(g, pose);
        if (pose.Kind == Activity.Football &&
            pose.Celebration > 0 && pose.Effects && !pose.ReducedMotion)
            Burst(g, 1 - pose.Celebration / 1.25f, true);
        switch (pose.Kind)
        {
            case Activity.Yarn:
                Yarn(g, pose, focus);
                break;
            case Activity.Football:
                Compress(g, pose, focus, 12);
                Football(g, pose.Rotation);
                break;
            case Activity.Bubble:
                if (pose.Celebration <= 0) Bubble(g, pose, t);
                else if (pose.Effects && !pose.ReducedMotion) Burst(g, 1 - pose.Celebration / .48f, false);
                break;
            case Activity.Butterfly:
                Butterfly(g, pose, t);
                break;
        }
        g.Restore(state);
    }

    static Pen Line(Color color, float width) => new(color, width)
    {
        StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
    };

    static void Shadow(Graphics g, ToyPose pose)
    {
        if (pose.Held || pose.Height >= 22) return;
        float weight = Math.Clamp(1 - pose.Height / 22, 0, 1);
        float width = (pose.Kind == Activity.Football ? 10 : 12) + weight * 4;
        float y = pose.Height + (pose.Kind == Activity.Football ? 13 : 14);
        using var shade = new SolidBrush(Color.FromArgb((int)(38 * weight), Ink));
        g.FillEllipse(shade, -width, y - 3, width * 2, 6);
        g.FillEllipse(shade, -width * .73f, y - 1.5f, width * 1.46f, 3);
    }

    // Compress into the hit surface, keeping the point of contact fixed.
    // The reciprocal scale gives the soft material somewhere to go.
    static void Compress(Graphics g, ToyPose pose, float focus, float radius)
    {
        if (pose.ReducedMotion) return;
        float softness = pose.Kind == Activity.Football ? .13f : .21f;
        float across = Abs(pose.Impact.X) * softness;
        float down = Abs(pose.Impact.Y) * softness;
        g.TranslateTransform(radius * CopySign(across, pose.Impact.X), radius * CopySign(down, pose.Impact.Y));
        float ratio = (1 - across) / (1 - down);
        g.ScaleTransform(focus * ratio, focus / ratio);
    }

    static void Yarn(Graphics g, ToyPose pose, float focus)
    {
        using var edge = Line(Paper, 4.6f);
        using var ink = Line(Color.FromArgb(112, 47, 27), 3.05f);
        using var gold = Line(Color.FromArgb(251, 158, 56), 1.95f);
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
        Compress(g, pose, focus, 14);

        var ball = new RectangleF(-14, -14, 28, 28);
        using var wool = new SolidBrush(Color.FromArgb(174, 65, 25));
        edge.Width = 4.9f;
        g.DrawEllipse(edge, ball);
        g.FillEllipse(wool, ball);
        using var circle = new GraphicsPath();
        circle.AddEllipse(ball);
        var winding = g.Save();
        g.SetClip(circle, CombineMode.Intersect);
        g.RotateTransform(-33 + pose.Rotation * (180 / PI));
        using var turns = new GraphicsPath();
        using var groove = Line(Color.FromArgb(136, 52, 20), 3.8f);
        using var twist = Line(Color.FromArgb(244, 119, 36), 2.75f);
        using var sheen = Line(Color.FromArgb(255, 229, 149), .8f);
        sheen.DashPattern = [2.3f, .78f];
        Wind(.24f, -12, 9);
        g.RotateTransform(74);
        Wind(.45f, -3, 5);
        g.RotateTransform(117);
        Wind(.34f, -3, 5);
        g.RotateTransform(124);
        Wind(.42f, 2, 4);
        g.Restore(winding);
        // The threads rotate under a stationary light source, even during
        // a fast throw. Keep the unspun fuzz attached to the ball.
        using var depth = new PathGradientBrush(circle)
        {
            CenterPoint = new(-5, -6),
            CenterColor = Color.FromArgb(109, 255, 241, 170),
            SurroundColors = [Color.FromArgb(134, 100, 24, 28)]
        };
        g.FillEllipse(depth, ball);
        ink.Width = 1.2f;
        g.DrawEllipse(ink, ball);
        gold.Width = .56f;
        g.RotateTransform(pose.Rotation * (180 / PI));
        for (int i = 0; i < 18; ++i)
        {
            g.RotateTransform(20 + 5 * Sin(2 * i));
            float y = 2.2f * Sin(i * 8);
            g.DrawBezier(gold, 13.1f, 0, 15.3f, y, 16 + .8f * Cos(i * 4), y + 1.5f, 14, y + 2.4f);
        }

        // Each turn is a small circle on the sphere, seen at an angle.
        // Draw its visible arc in two halves, from rim to crown and back.
        void Wind(float tilt, float start, int count)
        {
            turns.Reset();
            float c = Sqrt(1 - tilt * tilt);
            for (int i = 0; i < count; ++i)
            {
                float h = start + 3 * i;
                float radius = Sqrt(196 - h * h);
                float y = h / c, x = Sqrt(196 - y * y);
                float crown = h * c - radius * tilt;
                float k = 4f / 3 * Tan(.25f * Acos(-tilt * y / radius));
                float u = x + k * tilt * y, v = y - k * tilt * x;
                turns.StartFigure();
                turns.AddBezier(-x, y, -u, v, -k * radius, crown, 0, crown);
                turns.AddBezier(0, crown, k * radius, crown, u, v, x, y);
            }
            g.DrawPath(groove, turns);
            g.DrawPath(twist, turns);
            g.DrawPath(gold, turns);
            g.TranslateTransform(0, -.42f);
            g.DrawPath(sheen, turns);
            g.TranslateTransform(0, .42f);
        }
    }

    internal static void PaintGoal(Graphics g, int goals, float bend = 0)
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
        net.AddLine(17, 36, 51, 36);
        net.AddBezier(51, 36, 54 + bend, 52, 58 + bend, 65, 61, 77);
        net.AddLine(61, 77, 17, 77);
        net.CloseFigure();
        using var tint = new SolidBrush(Color.FromArgb(113, 40, 84, 94));
        g.FillPath(tint, net);
        using var mesh = Line(Color.FromArgb(206, Paper), 1);
        var saved = g.Save();
        g.SetClip(net, CombineMode.Intersect);
        for (int i = -24; i <= 100; i += 9)
        {
            g.DrawBezier(mesh, i, 36, i + 14 + bend, 50, i + 27 + bend, 63, i + 41, 77);
            g.DrawBezier(mesh, i, 36, i - 14 + bend, 50, i - 27 + bend, 63, i - 41, 77);
        }
        g.Restore(saved);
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

    static void Bubble(Graphics g, ToyPose pose, float t)
    {
        float breathe = .031f * Sin(t * 4);
        float drift = pose.ReducedMotion ? 0 : Math.Clamp(pose.Velocity.X / 140, -1, 1);
        float flow = Sin(2.6f * t) + .55f * drift;
        g.RotateTransform(drift * 10);
        g.ScaleTransform(1 + breathe, 1 / (1 + breathe));
        var ball = new RectangleF(-15, -15, 30, 30);
        using var circle = new GraphicsPath();
        circle.AddEllipse(ball);
        using var glass = new PathGradientBrush(circle)
        {
            CenterPoint = new(1.8f * drift, -1),
            CenterColor = Color.FromArgb(10, 208, 249, 255),
            SurroundColors = [Color.FromArgb(137, 145, 209, 255)],
            Blend = new Blend { Positions = [0, .12f, .48f, 1], Factors = [0, .55f, .95f, 1] }
        };
        // The film is almost clear face-on. The reflected colours collect
        // around the rim and flow past the stationary light from above.
        using var film = new LinearGradientBrush(ball, Mint, Rose, 75 + 11 * flow)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [Color.FromArgb(217, 134, 255, 209), Color.FromArgb(92, 115, 204, 252),
                    Color.FromArgb(14, 187, 220, 255), Color.FromArgb(44, 203, 164, 253),
                    Color.FromArgb(152, 255, 141, 204), Color.FromArgb(219, 255, 223, 108)],
                Positions = [0, .19f, .43f, .63f, .86f, 1]
            }
        };
        using var edge = Line(Color.FromArgb(148, 244, 253, 255), 1.9f);
        using var rim = Line(Color.FromArgb(147, 67, 133, 162), .67f);
        using var ray = Line(Color.White, 1);
        g.DrawEllipse(edge, ball);
        g.FillEllipse(glass, ball);
        g.FillEllipse(film, ball);
        g.DrawEllipse(rim, ball);
        ray.Color = Color.FromArgb(164, 241, 255, 255);
        ray.Width = .52f;
        g.DrawEllipse(ray, -13.86f, -13.86f, 27.72f, 27.72f);

        ray.Color = Color.FromArgb(252, 255, 240, 151);
        ray.Width = 1.18f;
        g.DrawArc(ray, -12.5f, -12.5f, 25, 25, 39 + 9 * flow, 51);
        ray.Width = 1.2f;
        ray.Color = Color.FromArgb(232, 255, 156, 218);
        g.DrawArc(ray, -12.8f, -12.8f, 25.6f, 25.6f, 94 + 9 * flow, 47);
        ray.Color = Color.FromArgb(231, 142, 255, 243);
        g.DrawArc(ray, -12.7f, -12.7f, 25.4f, 25.4f, -27 + 13 * Cos(3 * t), 48);
        ray.Color = Color.FromArgb(126, Color.White);
        ray.Width = .82f;
        g.DrawBezier(ray, -12, 4 - flow, -7, 9 + drift, 5, 7 + flow, 12, 2);
        g.DrawArc(ray, -10, -10, 20, 20, 56 + 6 * flow, 36);

        g.RotateTransform(-8 * drift);
        using var reflection = new GraphicsPath();
        reflection.AddBezier(-11.6f, -3, -12.4f, -6.8f, -8.4f, -11.7f, -5.3f, -11.3f);
        reflection.AddBezier(-5.3f, -11.3f, -2, -10, -9.7f, -8.6f, -11.6f, -3);
        g.FillPath(Brushes.White, reflection);
        g.FillEllipse(Brushes.White, -3.3f, -12.6f, 2.7f, 2.3f);
        g.FillEllipse(Brushes.White, -11.9f, -1.8f, 1.5f, 1.5f);
        if (pose.Effects)
        {
            // A glint travels over the film and briefly catches the light.
            // Keep the center transparent even on a dark desktop.
            float shine = .5f + .5f * Sin(t * 4.3f);
            ray.Color = Color.FromArgb((int)(80 + 165 * shine), Color.White);
            ray.Width = .55f + .45f * shine;
            g.DrawArc(ray, -14.5f, -14.5f, 29, 29, -58 + flow * 7, 13 + 9 * shine);
            float a = (-45 + flow * 7) * PI / 180;
            float x = 14.4f * Cos(a), y = 14.4f * Sin(a), r = .14f + 1.1f * shine * shine;
            g.FillEllipse(Brushes.White, x - r, y - r, 2 * r, 2 * r);
        }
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
