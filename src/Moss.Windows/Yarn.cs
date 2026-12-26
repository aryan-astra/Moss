using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using Moss.Core;

namespace Moss.Windows;

// The ball rolls on the desktop plane. Only the pet's target changes.
// Like the pet, this window never takes focus or captures mouse input.
internal sealed class Yarn : IDisposable
{
    private const float Radius = 16;
    private readonly Overlay overlay = new();
    private Bitmap? frame;
    private Rectangle workArea;
    private Vector2 center, velocity, previous, grip;
    private float scale, angle, idle, retreat, cooldown;
    private bool dragging;

    public bool Active { get; private set; }

    public void Toss(Point cursor, Rectangle area, float dpiScale)
    {
        Hide();
        if (!float.IsFinite(dpiScale) || dpiScale is < .5f or > 8 ||
            Math.Min(area.Width, area.Height) < 2 * (Radius + 4) * dpiScale) return;

        workArea = area;
        scale = dpiScale;
        previous = new(cursor.X, cursor.Y);
        center = Bound(previous);
        // Serve towards the open part of the screen, even from the tray.
        float side = center.X < area.Left + area.Width * .5f ? 1 : -1;
        float rise = center.Y < area.Top + area.Height * .5f ? 1 : -1;
        velocity = new Vector2(900 * side, rise * Random.Shared.Next(330, 625)) * scale;
        angle = idle = retreat = 0;
        cooldown = .2f;
        Active = true;
        Draw();
    }

    public PointerSample Update(PointerSample real, float dt, Rectangle area, float dpiScale)
    {
        if (!Active) return real;
        if (area != workArea || dpiScale != scale)
        {
            Hide();
            return real;
        }

        dt = float.IsFinite(dt) ? Math.Clamp(dt, 0, .25f) : 0;
        cooldown -= dt;
        Vector2 delta = real.Position - previous;
        float before = Vector2.Distance(previous, center);
        float distance = Vector2.Distance(real.Position, center);
        previous = real.Position;
        bool close = distance <= (Radius + 6) * scale;
        bool held = (real.Held & Buttons.Left) != 0;
        Vector2 start = center;

        if (!dragging && close && (real.Pressed & Buttons.Left) != 0)
        {
            grip = center - real.Position;
            dragging = held;
            velocity = held ? Vector2.Zero : new Vector2(300, -180) * scale;
            retreat = 0;
        }
        else if (!dragging)
        {
            // Count only movement away made by the user, never the ball's own travel.
            retreat = MathF.Max(0, retreat + (distance - before) / scale);
            if (!close && (real.Pressed != Buttons.None || real.Wheel != 0 ||
                (retreat > 65 && distance > 115 * scale)))
            {
                Hide();
                return real;
            }
            if (close && cooldown <= 0 && real.Held == Buttons.None && dt > 0 &&
                before > distance && delta.Length() > 290 * scale * dt)
            {
                velocity = Limit(delta * (.72f / dt));
                cooldown = .16f;
                retreat = 0;
            }
        }

        if (dragging && (held || delta != Vector2.Zero))
        {
            center = Bound(real.Position + grip);
            if (dt > 0)
                velocity = Vector2.Lerp(velocity, Limit((center - start) / dt), 1 - MathF.Exp(-28 * dt));
            dragging = held;
        }
        else
        {
            dragging = false;
            // Short steps preserve rebounds even at low frame rates.
            for (float time = dt; time > 0 && velocity != Vector2.Zero; )
            {
                float h = MathF.Min(time, 1f / 120);
                float decay = MathF.Exp(-1.1f * h);
                Vector2 next = center + velocity * ((1 - decay) / 1.1f);
                center = Bound(next);
                velocity *= decay;
                if (center.X != next.X) velocity.X *= -.76f;
                if (center.Y != next.Y) velocity.Y *= -.76f;
                if (velocity.LengthSquared() < 144 * scale * scale) velocity = Vector2.Zero;
                time -= h;
            }
        }

        if (center != start)
        {
            angle += (center.X - start.X + .35f * (center.Y - start.Y)) / (Radius * scale);
            Draw();
        }
        if (dragging || velocity != Vector2.Zero)
        {
            idle = 0;
            return real with { Position = center };
        }
        idle += dt;
        if (idle >= 25) Hide();
        return real;
    }

    private Vector2 Limit(Vector2 v) => v * MathF.Min(1, 1850 * scale / MathF.Max(1, v.Length()));

    private Vector2 Bound(Vector2 position)
    {
        float margin = (Radius + 4) * scale;
        return Vector2.Clamp(position, new(workArea.Left + margin, workArea.Top + margin),
            new(workArea.Right - margin, workArea.Bottom - margin));
    }

    private void Draw()
    {
        int half = (int)MathF.Ceiling(54 * scale);
        frame ??= new Bitmap(half * 2, half * 2, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(frame))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(half, half);
            g.ScaleTransform(scale, scale);
            using var shadow = new SolidBrush(Color.FromArgb(48, 53, 33, 51));
            g.FillEllipse(shadow, -16, 10, 35, 10);

            using var edge = new Pen(Color.FromArgb(255, 251, 236), 6) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var ink = new Pen(Color.FromArgb(84, 49, 40), 3.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var gold = new Pen(Color.FromArgb(255, 181, 47), 1.55f) { EndCap = LineCap.Round };
            using var curl = new GraphicsPath();
            float lift = MathF.Sin(angle * .45f) * 2;
            float side = center.X + 52 * scale < workArea.Right ? 1 : -1;
            curl.AddBezier(8 * side, 10, 18 * side, 20, 36 * side, 15, 33 * side, 8 + lift);
            curl.AddBezier(33 * side, 8 + lift, 29 * side, lift, 19 * side, 12, 31 * side, 14);
            curl.AddBezier(31 * side, 14, 39 * side, 16, 42 * side, 7, 48 * side, 10 + lift);
            g.DrawPath(edge, curl);
            g.DrawPath(ink, curl);
            g.DrawPath(gold, curl);

            var ball = new RectangleF(-Radius, -Radius, Radius * 2, Radius * 2);
            using var wool = new LinearGradientBrush(ball, Color.FromArgb(255, 228, 118),
                Color.FromArgb(236, 125, 25), 60);
            g.DrawEllipse(edge, ball);
            g.FillEllipse(wool, ball);
            using var circle = new GraphicsPath();
            circle.AddEllipse(ball);
            g.SetClip(circle);
            g.RotateTransform(-24 + angle * (180 / MathF.PI));
            using var thread = new Pen(wool, 3.6f);
            using var groove = new Pen(Color.FromArgb(186, 93, 23), 1.15f);
            using var sheen = new Pen(Color.FromArgb(255, 231, 138), 1.15f);
            // Each winding covers the ends of the threads beneath it.
            for (int i = 0; i < 3; ++i)
            {
                g.RotateTransform(120);
                for (int j = -1; j < 5; ++j)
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
        }
        overlay.Show(frame, new Point((int)MathF.Round(center.X) - half, (int)MathF.Round(center.Y) - half), 255);
    }

    public void Hide()
    {
        overlay.Hide();
        frame?.Dispose();
        frame = null;
        Active = dragging = false;
    }

    public void Dispose()
    {
        Hide();
        overlay.Dispose();
    }
}
