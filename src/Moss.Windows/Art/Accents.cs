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
    static readonly Color Sky = Color.FromArgb(131, 211, 248);

    public static void Draw(Graphics g, Preferences options, Pose pose, PointF head, PointF paw, RectangleF bounds,
        RectangleF headBounds = default)
    {
        if (!options.Effects) return;
        bool still = options.ReducedMotion || pose.ReducedMotion;
        if (!still && pose.Speech > 0) Voice(g, head, bounds, options.Pet, pose.Heading, pose.Speech);
        float t = still ? 0 : pose.Time;
        float p = still ? .45f : pose.Progress;
        float top = Max(18, bounds.Top - 14);
        switch (pose.Action)
        {
            case Act.Left or Act.Right or Act.Both:
                // In profile even a forward strike can land on the far side of the face.
                // Send the fan outwards from the projected contact, clear of both cheeks.
                bool aimed = pose.AimX != 0 || pose.AimY != 0;
                float dx = paw.X - head.X, dy = paw.Y - head.Y;
                float angle = Atan2(dx, dy);
                float rx = .5f * headBounds.Width * Sin(angle), ry = .5f * headBounds.Height * Cos(angle);
                float inset = Sqrt(rx * rx + ry * ry) - Sqrt(dx * dx + dy * dy);
                Impact(g, paw, angle, pose.Action == Act.Both, p, aimed, inset, PawVisibility(pose, inset));
                break;
            case Act.Run or Act.Bound when options.Anime && !still:
                Streaks(g, bounds, pose.Heading, pose.Phase);
                break;
            case Act.Bound when !still:
                Dust(g, pose.Heading, pose.Phase);
                break;
            case Act.Pat or Act.Purr when options.Anime:
                int tilt = pose.Direction < 0 ? -1 : 1;
                Heart(g, head, tilt, p * 1.24f, 1.22f, true);
                Heart(g, head, -tilt, p * 1.24f - .24f, .87f, true);
                if (pose.Action == Act.Pat)
                    Spark(g, head.X + tilt * 59, head.Y - 5 - 30 * p, .68f * Pulse(p * 1.4f - .26f), .13f);
                break;
            case Act.Purr:
                Heart(g, head, -1, p * 1.23f, 1);
                Heart(g, head, 1, p * 1.23f - .23f, .76f);
                break;
            case Act.Pat:
                int near = pose.Direction < 0 ? -1 : 1;
                Heart(g, head, near, p * 1.46f, .94f);
                Heart(g, head, -near, p * 1.34f - .26f, 1.07f);
                Spark(g, head.X + 54 * near, Max(14, head.Y - 18 - 19 * p), .51f * Pulse(1.7f * p - .67f), p);
                break;
            case Act.Dizzy:
                Stars(g, Math.Clamp(head.X, 64, 156), Max(27, bounds.Top - 13), p, pose.Direction, options.Anime);
                break;
            case Act.Sleep:
                float x = Min(179, head.X + Math.Clamp(.4f * headBounds.Width, 21, 30));
                Sleep(g, x, top + 3 + 1.5f * Sin(2 * t), .72f);
                Sleep(g, x + 16, Max(14, top - 10 + 2 * Sin(2 * t - .9f)), 1);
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
            case Act.Wake when options.Anime:
                Emphasis(g, head.X + 36, Max(34, head.Y - 29), Pulse((p - .13f) * 1.15f));
                break;
            case Act.Wake:
                Spark(g, head.X + 38, top + 12, Pulse(p), .2f);
                Spark(g, head.X + 22, top, .56f * Pulse(p), -.2f);
                break;
            case Act.Dance:
                Note(g, Max(17, bounds.Left - 20), head.Y - 14, 5 * t, Mint);
                Note(g, Min(203, bounds.Right + 21), head.Y - 25, 5 * t + PI, Rose);
                if (options.Anime)
                {
                    // Answer the raised paw on each half beat.
                    float beat = Sin(4 * Tau * p);
                    Spark(g, Max(16, bounds.Left - 19), head.Y + 9, -.76f * beat, -.12f);
                    Spark(g, Min(204, bounds.Right + 19), head.Y - 2, .76f * beat, .12f);
                }
                break;
            case Act.Speak:
                Speak(g, head.X, bounds.Top - (options.Outline ? 3 : 0), p, Roster.Voice(options.Pet), options.Anime);
                break;
            case Act.Groom:
                Spark(g, head.X - 38, head.Y - 11, .79f * Pulse(p), .16f);
                Spark(g, head.X - 26, head.Y - 26, .5f * Pulse(p * 1.3f - .3f), -.2f);
                break;
            case Act.Wave:
                // A wave can clear the cheek or lift above the whole head in profile.
                float side = paw.X < head.X ? -1 : 1;
                float offset = Abs(paw.X - head.X);
                float cheek = Min(.5f * headBounds.Width - offset, paw.Y - headBounds.Top);
                float waveX = paw.X + side * Max(12, cheek + 6);
                float waveY = paw.Y - 6 - 2 * Sin(6 * PI * p);
                float size = Pulse(p) * PawVisibility(pose, cheek) * Min(1, offset / 10);
                float room = Min(side < 0 ? waveX : 220 - waveX, waveY);
                Breeze(g, waveX, waveY, side, Min(size, (room - 4) / 16), false);
                break;
            case Act.Sniff:
                float nose = Sin(pose.Heading) < 0 ? -1 : 1;
                Breeze(g, head.X + nose * (36 + 4 * Cos(10 * PI * p)), head.Y + 9, nose, Pulse(p), true);
                break;
            case Act.Yawn:
                Bubble(g, head.X + 39, head.Y - 21 * p, 4.6f * Pulse(p));
                Bubble(g, head.X + 48, head.Y - 9 - 26 * p, 2.7f * Pulse(p * 1.3f - .3f));
                break;
            case Act.Shake:
                for (int i = 0; i < 4; i++)
                {
                    float age = (p * 2 + i * .25f) % 1;
                    float sign = i % 2 == 0 ? -1 : 1;
                    Drop(g, head.X + sign * (34 + 34 * age), head.Y - 42 * Sin(2.2f * age) + i * 8,
                        Pulse(age) * Pulse(p), sign * (1.1f + age));
                }
                break;
            case Act.Build:
                float stroke = (p - (p < .6f ? .28f : .73f)) * 4;
                Spark(g, paw.X + 15 * pose.Direction * Cos(pose.Heading), paw.Y + 8 - 12 * stroke,
                    .76f * Pulse(stroke), .42f + stroke);
                break;
            case Act.Jump when options.Anime && !still:
                for (int sign = -1; sign <= 1; sign += 2)
                    StrokePair(g, 110 + sign * 25, bounds.Bottom + 6, sign, PI / 2 - .21f, pose.Lift);
                break;
            case Act.Jump when !still:
                Lift(g, bounds, pose.Lift);
                break;
            case Act.Land when !still:
                Puff(g, p);
                break;
            case Act.Pounce:
                if (!still) Puff(g, (p - .65f) * 2.85f);
                Impact(g, paw, pose.Heading, true, still ? .45f : (p - .56f) * 2.27f);
                break;
            case Act.Kick:
                Impact(g, paw, pose.Heading, false, (p - .19f) * 1.65f);
                break;
        }
    }

    // Two ink curves grow with the syllable, clear of whiskers and earcups.
    // Paint after measuring the silhouette so they never shift the pointer.
    static void Voice(Graphics g, PointF head, RectangleF bounds, Species pet, float heading, float level)
    {
        float side = Sin(heading) < -.2f ? -1 : 1;
        float edge = side > 0 ? bounds.Right - head.X : head.X - bounds.Left;
        // A cat's swaying tail can extend well beyond the cheeks.
        float reach = pet is Species.Cat or Species.BlackCat ? 38 : 60;
        float x = head.X + side * (Math.Clamp(edge, 30, reach) + 8);
        float y = Min(head.Y + 8, 113);
        if (x < 18 || x > 202) return;
        using var waves = new GraphicsPath();
        for (int i = 0; i < 2; i++)
        {
            float start = x + side * i * (6 + 2 * level);
            float h = (3 + 2.5f * level) * (1 + i);
            float bend = start + side * .54f * h;
            waves.StartFigure();
            waves.AddBezier(start, y - h, bend, y - .5f * h, bend, y + .5f * h, start, y + h);
        }
        using var rim = RoundPen(Paper, 6);
        using var ink = RoundPen(Ink, 3.1f);
        g.DrawPath(rim, waves);
        g.DrawPath(ink, waves);
    }

    static void Emphasis(Graphics g, float x, float y, float size)
    {
        if (size < .2f) return;
        using var rays = new GraphicsPath();
        rays.AddPolygon(new PointF[] { new(0, -4), new(-3, -19), new(3, -18) });
        rays.AddPolygon(new PointF[] { new(5, -1), new(12, -22), new(19, -17) });
        rays.AddPolygon(new PointF[] { new(8, 4), new(23, -4), new(24, 2) });
        Place(rays, x, y, size);
        Sticker(g, rays, Gold);
    }

    // As the pet turns away from a side view, split the trail around its body.
    static void Streaks(Graphics g, RectangleF bounds, float heading, float phase)
    {
        float y = bounds.Top + bounds.Height * .63f;
        for (int side = -1; side <= 1; side += 2)
        {
            float size = Math.Clamp(1 - side * Sin(heading) * 1.8f, 0, 1) * (.88f + .12f * Sin(phase));
            float x = side < 0 ? bounds.Left - 7 : bounds.Right + 7;
            float room = side < 0 ? x : 220 - x;
            StrokePair(g, x, y, side, -.68f * Cos(heading), Min(size, (room - 4) / 29));
        }
    }

    static void StrokePair(Graphics g, float x, float y, int side, float angle, float size)
    {
        if (size < .2f) return;
        using var strokes = new GraphicsPath();
        strokes.AddBezier(0, 0, 2, -4, 15, -1, 28, 0);
        strokes.AddBezier(28, 0, 11, 1, 2, 3, 0, 0);
        strokes.CloseFigure();
        strokes.AddBezier(3, 8, 5, 5, 11, 7, 20, 8);
        strokes.AddBezier(20, 8, 11, 9, 6, 10, 3, 8);
        strokes.CloseFigure();
        float c = size * Cos(angle), s = size * Sin(angle);
        using var matrix = new Matrix(side * c, s, -side * s, c, x, y);
        strokes.Transform(matrix);
        using var edge = RoundPen(Paper, 3.2f * size);
        using var ink = new SolidBrush(Ink);
        g.DrawPath(edge, strokes);
        g.FillPath(ink, strokes);
    }

    // Each little star swings closer on the lower arc. The glints stay on
    // the lit edge while the amber rim turns with the star.
    static void Stars(Graphics g, float x, float y, float p, float direction, bool anime)
    {
        float size = Pulse(p);
        if (size < .12f) return;
        float spin = direction < 0 ? -1 : 1;
        float phase = spin * (1.83f * Tau * p + .2f * Sin(p * Tau)) + .58f;
        float width = 46 * (.46f + .54f * size);
        using var tail = RoundPen(Color.FromArgb((int)(220 * size), Paper), 2.7f * size);
        using var glint = RoundPen(Color.FromArgb(255, 250, 183), 2 * size);
        using var amber = new SolidBrush(Color.FromArgb(247, 151, 51));
        for (int i = 0; i < 3; i++)
        {
            float a = phase + i * Tau / 3;
            float cx = x + width * Cos(a), cy = y + size * (9 * Sin(a) - 3 * Cos(a));
            float k = (.86f + .18f * Sin(a)) * size;
            PointF Trail(float back)
            {
                float b = a - spin * back;
                return new(x + width * Cos(b), y + size * (9 * Sin(b) - 3 * Cos(b)));
            }
            g.DrawBezier(tail, Trail(.15f), Trail(.37f), Trail(.57f), Trail(.82f));
            using var star = new GraphicsPath();
            for (int j = 0; j < 5; j++)
            {
                float b = j * Tau / 5 - PI * .5f;
                PointF Point(float turn, float r) => new(r * Cos(b + turn), r * Sin(b + turn));
                star.AddBezier(Point(-PI / 5, 5.4f), Point(-.13f, 9), Point(-.14f, 11.2f), Point(0, 11.2f));
                star.AddBezier(Point(0, 11.2f), Point(.14f, 11.2f), Point(.13f, 9), Point(PI / 5, 5.4f));
            }
            star.CloseFigure();
            Place(star, cx, cy, k, a * .72f);
            Sticker(g, star, anime && i == 1 ? Rose : Gold);
            using var clip = new Region(star);
            var state = g.Save();
            g.SetClip(clip, CombineMode.Intersect);
            g.FillEllipse(anime && i == 1 ? Brushes.Crimson : amber, cx - 10 * k, cy + 3.4f * k, 24 * k, 14 * k);
            g.DrawLine(glint, cx - 3 * k, cy - 1.5f * k, cx - k, cy - 3 * k);
            g.Restore(state);
        }
    }

    static void Breeze(Graphics g, float x, float y, float side, float size, bool sniff)
    {
        if (size < .15f) return;
        using var path = new GraphicsPath();
        if (sniff)
        {
            path.AddBezier(0, 0, 6, -8, 9, 2, 15, -6);
            path.StartFigure();
            path.AddBezier(3, 6, 8, 1, 11, 8, 16, 1);
        }
        else
        {
            path.AddBezier(0, -9, 5, -6, 6, 0, 4, 4);
            path.StartFigure();
            path.AddBezier(9, -11, 13, -8, 14, -5, 13, -2);
        }
        using var m = new Matrix(side * size, 0, 0, size, x, y);
        path.Transform(m);
        using var edge = RoundPen(Ink, 5 * size);
        using var line = RoundPen(sniff ? Paper : Gold, 2.6f * size);
        g.DrawPath(edge, path);
        g.DrawPath(line, path);
    }

    static void Bubble(Graphics g, float x, float y, float r)
    {
        if (r < .8f) return;
        Dot(g, x, y, r, Sky);
        g.FillEllipse(Brushes.White, x - r * .68f, y - r * .68f, r * .8f, r * .8f);
    }

    static void Drop(Graphics g, float x, float y, float size, float angle)
    {
        if (size < .2f) return;
        using var path = new GraphicsPath();
        path.AddBezier(0, 6, -2, 3, -7, -5, 0, -5);
        path.AddBezier(0, -5, 7, -5, 2, 3, 0, 6);
        path.CloseFigure();
        Place(path, x, y, size, angle);
        Sticker(g, path, Sky);
    }

    static void Lift(Graphics g, RectangleF bounds, float lift)
    {
        if (lift < .14f) return;
        using var ink = RoundPen(Ink, 4.6f * lift);
        using var shine = RoundPen(Paper, 2.3f * lift);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = 110 + side * 24, y = bounds.Bottom + 7;
            g.DrawLine(ink, x, y, x + side * 4, y + 15 * lift);
            g.DrawLine(shine, x, y, x + side * 4, y + 15 * lift);
        }
    }

    static void Puff(Graphics g, float p)
    {
        float size = Pulse(p);
        if (size < .2f) return;
        for (int side = -1; side <= 1; side += 2)
        {
            float x = 110 + side * (34 + 28 * p);
            Dot(g, x, 146 - 5 * p, 3.8f * size, Paper);
            Dot(g, x + side * 11, 140 - 11 * p, 2 * size, Paper);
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

    static void Heart(Graphics g, PointF head, int side, float p, float size, bool anime = false)
    {
        float scale = Pulse(p) * size;
        if (scale < .15f) return;
        float x = head.X + side * ((anime ? 42 : 37) + 7 * Sin(PI * p));
        float y = Max(14, head.Y - 17 - 43 * p);
        using var path = new GraphicsPath();
        path.AddBezier(0, -4, 5, -13, 16, -5, 6, 3);
        path.AddBezier(6, 3, 4, 5, 2, 7, 0, 8);
        path.AddBezier(0, 8, -3, 5, -10, 1, -9, -4);
        path.AddBezier(-9, -4, -8, -9, -3, -10, 0, -4);
        path.CloseFigure();
        Place(path, x, y, scale, side * .26f);
        Sticker(g, path, Rose);
        if (anime)
        {
            using var shadow = new GraphicsPath();
            shadow.AddBezier(-7, 1, -2, 4, 5, 1, 9, -4);
            shadow.AddBezier(9, -4, 9, .5f, 3, 6, 0, 8);
            shadow.CloseFigure();
            Place(shadow, x, y, scale, side * .26f);
            g.FillPath(Brushes.Crimson, shadow);
        }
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

    // A near paw can wave in front of the cheek. A far paw disappears as
    // soon as it slips inside the silhouette. Ease between the two on a turn.
    static float PawVisibility(Pose pose, float inset)
    {
        float side = pose.Action switch
        {
            Act.Left => -1,
            Act.Right => 1,
            Act.Wave => pose.Direction,
            _ => 0
        };
        float depth = Max(side * Sin(pose.Heading), -Cos(pose.Heading));
        float far = Math.Clamp(2 * depth, 0, 1);
        return Math.Clamp((15 - 11 * far - inset) / 7, 0, 1);
    }

    static void Impact(Graphics g, PointF paw, float heading, bool both, float p, bool aimed = false,
        float inset = 0, float visibility = 1)
    {
        float size = aimed ? .8f * Pulse((p - .23f) / (Choreography.OpenPawsAt - .23f))
            : Pulse((p - .13f) * 1.25f);
        size *= visibility;
        if (size < .15f) return;
        float spread = both ? .91f : .76f;
        // The two outside rays travel only cos(spread) as far away from the head.
        float r = Max((both ? 14 : 10) + p * 10, (inset + 4) / Cos(spread));
        using var rays = new GraphicsPath();
        for (int i = -1; i <= 1; i++)
        {
            float a = heading + i * spread;
            float end = r + (i == 0 ? 10 : 7) * size;
            float x = paw.X + end * Sin(a), y = paw.Y + end * Cos(a);
            if (x is < 4 or > 216 || y is < 4 or > 216) continue;
            rays.StartFigure();
            rays.AddLine(paw.X + r * Sin(a), paw.Y + r * Cos(a), x, y);
        }
        if (rays.PointCount == 0) return;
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

    static void Speak(Graphics g, float x, float crown, float progress, string voice, bool anime)
    {
        // Outline the glyphs so they antialias cleanly on the transparent overlay.
        using var family = new FontFamily("Segoe UI");
        using var text = new GraphicsPath();
        text.AddString(voice, family, (int)FontStyle.Bold, 17, PointF.Empty, null);
        RectangleF b = text.GetBounds();
        float w = Max(28, b.Width / 2 + 13);
        // Reserve two pixels above and three below the balloon. Tuck the
        // pointer away first, then compress the paper on tall-eared pets.
        // Preserve the glyphs' proportions even in a very shallow space.
        float room = Max(1, crown - 5);
        float tail = Math.Clamp((room - 30) / 12, 0, 1);
        float sy = Min(1, room / (34 + 8 * tail));
        float zoom = Min(1, 1.32f * sy);
        float inset = (w + (anime ? 9 : 3)) * zoom + 2;
        x = Math.Clamp(x, inset, 220 - inset);
        float lift = Min(3 * Sin(PI * progress), Max(0, room - 42));
        float y = crown - 3 - lift - (17 + 8 * tail) * sy;
        using var balloon = new GraphicsPath();
        if (anime)
        {
            // Keep the corners outside the glyphs, even for the longest calls.
            balloon.AddLines(new PointF[] {
                new(-w + 10, 14), new(-w + 3, 9), new(-w - 6, 11), new(-w, 1),
                new(-w - 5, -9), new(-w + 5, -8), new(-w + 9, -14),
                new(w - 8, -14), new(w - 4, -8), new(w + 6, -11), new(w, -1),
                new(w + 5, 9), new(w - 5, 8), new(w - 9, 14)
            });
        }
        else
        {
            balloon.AddArc(-w, -14, 28, 28, 90, 180);
            balloon.AddArc(w - 28, -14, 28, 28, -90, 180);
        }
        if (tail > 0)
        {
            balloon.AddBezier(6, 14, 4, 14 + 4 * tail, -1, 14 + 7 * tail, -7, 14 + 8 * tail);
            balloon.AddBezier(-7, 14 + 8 * tail, -4, 14 + 4 * tail, -4, 14 + 2 * tail, -5, 14);
        }
        balloon.CloseFigure();
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(zoom, sy);
        Sticker(g, balloon, Paper);
        g.Restore(state);
        Place(text, x - (b.Left + b.Width / 2) * zoom, y - (b.Top + b.Height / 2) * zoom, zoom);
        using var ink = new SolidBrush(Ink);
        g.FillPath(ink, text);
    }
}
