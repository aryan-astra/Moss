using Moss.Core;
using static System.Math;

namespace Moss.Linux;

internal sealed partial class PetRenderer
{
    const int Ink = 0x423238, Paper = 0xfffbec, Gold = 0xffd052, Rose = 0xff7087, Mint = 0x6edeb8, Sky = 0x83d3f8;

    void Solid(int rgb) => cairo_set_source_rgba(canvas, (rgb >> 16) / 255d, ((rgb >> 8) & 255) / 255d,
        (rgb & 255) / 255d, 1);

    void Fill(int color)
    {
        Solid(color);
        cairo_fill(canvas);
    }

    void Stroke(int color, double width, bool preserve = false)
    {
        Solid(color);
        cairo_set_line_width(canvas, width);
        if (preserve) cairo_stroke_preserve(canvas);
        else cairo_stroke(canvas);
    }

    void Line(double x, double y, double endX, double endY)
    {
        cairo_move_to(canvas, x, y);
        cairo_line_to(canvas, endX, endY);
    }

    void Ellipse(double x, double y, double rx, double ry, double start = 0, double end = Tau)
    {
        cairo_save(canvas);
        cairo_translate(canvas, x, y);
        cairo_scale(canvas, rx, ry);
        cairo_arc(canvas, 0, 0, 1, start, end);
        cairo_restore(canvas);
    }

    void Sticker(int color)
    {
        cairo_close_path(canvas);
        Stroke(Paper, 6, true);
        Stroke(Ink, 3.1, true);
        Fill(color);
    }

    void Dot(double x, double y, double radius, int color)
    {
        if (radius < .65) return;
        cairo_arc(canvas, x, y, radius, 0, Tau);
        Sticker(color);
    }

    static double Pulse(double progress) => Sin(PI / 2 * Clamp(Min(progress * 5, (1 - progress) * 3), 0, 1));

    void Accents(Preferences options, Pose pose)
    {
        bool still = pose.ReducedMotion;
        double t = still ? 0 : pose.Time, p = still ? .45 : pose.Progress;
        double top = Max(18, Bounds.Top - 14), x = Head.X, y = Head.Y;
        int side = pose.Direction < 0 ? -1 : 1;
        switch (pose.Action)
        {
            case Act.Pat or Act.Purr:
                Heart(side, p * 1.24, options.Anime ? 1.22 : 1, options.Anime);
                Heart(-side, p * 1.24 - .24, options.Anime ? .87 : .76, options.Anime);
                if (pose.Action == Act.Pat)
                    Spark(x + side * 55, y - 5 - 30 * p, .65 * Pulse(p * 1.4 - .26), .13);
                break;
            case Act.Dizzy:
                Stars(Clamp(x, 64, 156), Max(27, Bounds.Top - 13), p, side, options.Anime);
                break;
            case Act.Sleep:
                double right = Min(179, x + 23);
                Sleep(right, top + 9 + 2 * Sin(2 * t), .72);
                Sleep(right + 18, Max(14, top - 6 + 3 * Sin(2 * t - .9)), 1);
                break;
            case Act.Busy:
                for (int i = -1; i <= 1; i++)
                {
                    double lift = still ? 0 : Max(0, Sin(6 * t - 1.1 * i));
                    Dot(x + 12 * i, top - 5 * lift, 3.2, lift > .5 ? Mint : Paper);
                }
                break;
            case Act.Tumble:
                for (int i = 0; i < 3; i++)
                {
                    double a = Tau * (side * p + i / 3d);
                    Spark(110 + 44 * Cos(a), top + 10 + 12 * Sin(a), Pulse(p) * (.87 + .22 * Sin(a)), a);
                }
                break;
            case Act.Wake:
                Spark(x + 38, top + 12, Pulse(p), .2);
                Spark(x + 22, top, .56 * Pulse(p), -.2);
                break;
            case Act.Dance:
                Note(Max(17, Bounds.Left - 10), y - 14, 5 * t, Mint);
                Note(Min(203, Bounds.Right + 10), y - 25, 5 * t + PI, Rose);
                if (options.Anime)
                {
                    double beat = .76 * Sin(4 * Tau * p);
                    Spark(Max(16, Bounds.Left - 16), y + 9, -beat, -.12);
                    Spark(Min(204, Bounds.Right + 16), y - 2, beat, .12);
                }
                break;
            case Act.Speak:
                Speak(x, Max(18, Bounds.Top - 24 - 3 * Sin(PI * p)), Roster.Voice(options.Pet));
                break;
            case Act.Groom:
                Spark(x - 38, y - 11, .79 * Pulse(p), .16);
                Spark(x - 26, y - 26, .5 * Pulse(1.3 * p - .3), -.2);
                break;
            case Act.Wave:
                if (Cos(pose.Heading) < 0) side = -side;
                Breeze(Contact.X + side * 14, Contact.Y - 9 - 3 * Sin(6 * PI * p), side, Pulse(p), false);
                break;
            case Act.Sniff:
                side = Sin(pose.Heading) < 0 ? -1 : 1;
                Breeze(x + side * (36 + 4 * Cos(10 * PI * p)), y + 9, side, Pulse(p), true);
                break;
            case Act.Yawn:
                Dot(x + 39, y - 21 * p, 4.6 * Pulse(p), Sky);
                Dot(x + 48, y - 9 - 26 * p, 2.7 * Pulse(1.3 * p - .3), Sky);
                break;
            case Act.Shake:
                for (int i = 0; i < 4; i++)
                {
                    double age = (p * 2 + i * .25) % 1;
                    int sign = i % 2 == 0 ? -1 : 1;
                    Dot(x + sign * (34 + 34 * age), y - 42 * Sin(2.2 * age) + i * 8, 3.8 * Pulse(age) * Pulse(p), Sky);
                }
                break;
            case Act.Build:
                double stroke = (p - (p < .6 ? .28 : .73)) * 4;
                Spark(Contact.X + 15 * side * Cos(pose.Heading), Contact.Y + 8 - 12 * stroke,
                    .76 * Pulse(stroke), .42 + stroke);
                break;
            case Act.Left or Act.Right or Act.Both:
                Impact(pose.Heading, pose.Action == Act.Both, p);
                break;
            case Act.Pounce:
                if (!still) Puff((p - .65) * 2.85);
                Impact(pose.Heading, true, still ? .45 : (p - .56) * 2.27);
                break;
            case Act.Kick:
                Impact(pose.Heading, false, (p - .19) * 1.65);
                break;
            case Act.Land when !still:
                Puff(p);
                break;
            case Act.Jump when !still && pose.Lift > .14:
                for (int sign = -1; sign <= 1; sign += 2)
                    Line(110 + sign * 24, Bounds.Bottom + 7, 110 + sign * 28, Bounds.Bottom + 7 + 15 * pose.Lift);
                Stroke(Ink, 4.6 * pose.Lift, true);
                Stroke(Paper, 2.3 * pose.Lift);
                break;
            case Act.Run or Act.Bound when options.Anime && !still:
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    double width = Clamp(1 - sign * Sin(pose.Heading) * 1.8, 0, 1) * (.88 + .12 * Sin(pose.Phase));
                    double dx = sign < 0 ? Bounds.Left - 7 : Bounds.Right + 7;
                    double room = sign < 0 ? dx : 220 - dx;
                    double dy = Bounds.Top + Bounds.Height * .63;
                    if (width < .2 || room < 10) continue;
                    double trail = Min(room - 4, width * 28);
                    Line(dx, dy, dx + sign * trail, dy - .46 * trail * Cos(pose.Heading));
                    Line(dx, dy + 8, dx + sign * trail * .64, dy + 8 - .3 * trail * Cos(pose.Heading));
                    Stroke(Paper, 5, true);
                    Stroke(Ink, 2.3);
                }
                break;
            case Act.Bound when !still:
                for (int i = 0; i < 3; i++)
                {
                    double u = (pose.Phase / Tau + i / 3d) % 1;
                    double dx = -(27 + 43 * u) * Sin(pose.Heading) + (i == 0 ? -1 : 1) * 25 * Cos(pose.Heading);
                    Dot(110 + dx, 145 - 12 * u * u, 3.4 * Sin(PI * u), Paper);
                }
                break;
        }
    }

    void Place(double x, double y, double scale, double angle)
    {
        cairo_save(canvas);
        cairo_translate(canvas, x, y);
        cairo_rotate(canvas, angle);
        cairo_scale(canvas, scale, scale);
    }

    void Heart(int side, double p, double factor, bool anime)
    {
        double k = Pulse(p) * factor;
        if (k < .15) return;
        double x = Head.X + side * ((anime ? 42 : 37) + 7 * Sin(PI * p));
        double y = Max(14, Head.Y - 17 - 43 * p);
        Place(x, y, k, side * .26);
        cairo_move_to(canvas, 0, -4);
        cairo_curve_to(canvas, 5, -13, 16, -5, 6, 3);
        cairo_curve_to(canvas, 4, 5, 2, 7, 0, 8);
        cairo_curve_to(canvas, -3, 5, -10, 1, -9, -4);
        cairo_curve_to(canvas, -8, -9, -3, -10, 0, -4);
        cairo_restore(canvas);
        Sticker(Rose);
        cairo_arc(canvas, x - 4.5 * k, y - 4.5 * k, 1.5 * k, 0, Tau);
        Fill(0xffe4e1);
    }

    void Stars(double x, double y, double p, int side, bool anime)
    {
        double k = Pulse(p);
        if (k < .12) return;
        double phase = side * (1.83 * Tau * p + .2 * Sin(p * Tau)) + .58;
        double width = 46 * (.46 + .54 * k);
        for (int i = 0; i < 3; i++)
        {
            double a = phase + i * Tau / 3;
            double cx = x + width * Cos(a), cy = y + k * (9 * Sin(a) - 3 * Cos(a));
            for (int j = 0; j < 7; j++)
            {
                double b = a - side * (.15 + .11 * j);
                cairo_line_to(canvas, x + width * Cos(b), y + k * (9 * Sin(b) - 3 * Cos(b)));
            }
            Stroke(Paper, 2.7 * k);
            Place(cx, cy, (.86 + .18 * Sin(a)) * k, a * .72);
            for (int j = 0; j < 10; j++)
            {
                double b = j * Tau / 10 - PI / 2, r = j % 2 == 0 ? 11.2 : 5.4;
                cairo_line_to(canvas, r * Cos(b), r * Sin(b));
            }
            cairo_restore(canvas);
            Sticker(anime && i == 1 ? Rose : Gold);
            Line(cx - 3 * k, cy - 1.5 * k, cx - k, cy - 3 * k);
            Stroke(0xfffab7, 2 * k);
        }
    }

    void Sleep(double x, double y, double scale)
    {
        Place(x, y, scale, -.18);
        Line(-6, -6, 5, -6);
        cairo_line_to(canvas, -6, 6);
        cairo_line_to(canvas, 6, 6);
        Stroke(Paper, 6.5, true);
        Stroke(0x4f4c89, 3.6);
        cairo_restore(canvas);
    }

    void Spark(double x, double y, double scale, double angle)
    {
        if (scale < .15) return;
        Place(x, y, scale, angle);
        cairo_move_to(canvas, 0, -10);
        cairo_curve_to(canvas, 2, -3, 2, -3, 8, 0);
        cairo_curve_to(canvas, 2, 2, 2, 3, 0, 10);
        cairo_curve_to(canvas, -2, 3, -2, 2, -8, 0);
        cairo_curve_to(canvas, -2, -3, -2, -3, 0, -10);
        cairo_restore(canvas);
        Sticker(Gold);
    }

    void Note(double x, double y, double beat, int color)
    {
        Place(x, Max(17, y + 6 * Sin(beat)), .9, .18 + .24 * Cos(beat));
        cairo_move_to(canvas, -2, 3);
        cairo_curve_to(canvas, -12, 1, -12, 12, -4, 10);
        cairo_curve_to(canvas, 3, 9, 1, 6, 1, -5);
        cairo_curve_to(canvas, 4, -4, 6, -2, 6, 0);
        cairo_curve_to(canvas, 10, -9, 1, -7, 1, -11);
        cairo_line_to(canvas, -2, -11);
        cairo_restore(canvas);
        Sticker(color);
    }

    void Speak(double x, double y, string text)
    {
        cairo_select_font_face(canvas, "sans-serif", 0, 1);
        cairo_set_font_size(canvas, 17);
        cairo_text_extents(canvas, text, out var box);
        double w = Clamp(box.Width / 2 + 13, 28, 105);
        x = Clamp(x, w + 4, 216 - w);
        cairo_arc(canvas, x - w + 14, y, 14, PI / 2, 1.5 * PI);
        cairo_arc(canvas, x + w - 14, y, 14, -PI / 2, PI / 2);
        cairo_line_to(canvas, x + 6, y + 14);
        cairo_curve_to(canvas, x + 4, y + 18, x - 1, y + 21, x - 7, y + 22);
        cairo_curve_to(canvas, x - 4, y + 18, x - 4, y + 16, x - 5, y + 14);
        Sticker(Paper);
        cairo_move_to(canvas, x - box.Left - box.Width / 2, y - box.Top - box.Height / 2);
        cairo_text_path(canvas, text);
        Fill(Ink);
    }

    void Breeze(double x, double y, int side, double k, bool sniff)
    {
        if (k < .15) return;
        Place(x, y, k, 0);
        cairo_scale(canvas, side, 1);
        if (sniff)
        {
            cairo_move_to(canvas, 0, 0);
            cairo_curve_to(canvas, 6, -8, 9, 2, 15, -6);
            cairo_move_to(canvas, 3, 6);
            cairo_curve_to(canvas, 8, 1, 11, 8, 16, 1);
        }
        else
        {
            cairo_move_to(canvas, 0, -9);
            cairo_curve_to(canvas, 5, -6, 6, 0, 4, 4);
            cairo_move_to(canvas, 9, -11);
            cairo_curve_to(canvas, 13, -8, 14, -5, 13, -2);
        }
        Stroke(Ink, 5, true);
        Stroke(sniff ? Paper : Gold, 2.6);
        cairo_restore(canvas);
    }

    void Impact(double heading, bool both, double p)
    {
        double k = Pulse((p - .13) * 1.25);
        if (k < .15) return;
        for (int i = -1; i <= 1; i++)
        {
            double a = heading + i * (both ? .91 : .76);
            double r = (both ? 14 : 10) + p * 10, end = r + (i == 0 ? 10 : 7) * k;
            Line(Contact.X + r * Sin(a), Contact.Y + r * Cos(a), Contact.X + end * Sin(a), Contact.Y + end * Cos(a));
        }
        Stroke(Ink, 5 * k, true);
        Stroke(Gold, 2.8 * k);
    }

    void Puff(double p)
    {
        double k = Pulse(p);
        if (k < .2) return;
        for (int side = -1; side <= 1; side += 2)
        {
            double x = 110 + side * (34 + 28 * p);
            Dot(x, 146 - 5 * p, 3.8 * k, Paper);
            Dot(x + side * 11, 140 - 11 * p, 2 * k, Paper);
        }
    }
}
