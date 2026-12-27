using Moss.Core;
using static System.Math;

namespace Moss.Linux;

internal sealed partial class PetRenderer
{
    // Project the near cup and shorten the far side as the head turns.
    void Headphones(Pose pose)
    {
        if (HeadBounds.Width <= 0 || HeadBounds.Height <= 0) return;
        const int ink = 0x202038, gold = 0xffc466;
        double turn = Sin(pose.Heading);
        double beat = pose.ReducedMotion || !float.IsFinite(pose.Beat) ? 0 : Clamp(pose.Beat, 0, 1);
        cairo_save(canvas);
        cairo_translate(canvas, Head.X, Head.Y);
        if (!pose.ReducedMotion && pose.Action is Act.Roll or Act.Tumble)
            cairo_rotate(canvas, (pose.Direction < 0 ? -PI : PI) * (1 - Cos(PI * pose.Progress)));
        cairo_scale(canvas, HeadBounds.Width / (turn < 0 ? -48 : 48), HeadBounds.Height / 42);

        turn = Abs(turn);
        double near = 26 - 17 * turn * turn, far = 1 - 1.85 * turn;
        double crown = -4 * turn, sweep = 68 * PI / 180 * Clamp((1 - turn) * 2.25, 0, 1);
        void Band(int color, double width, double y)
        {
            Ellipse(crown, y, near + crown, 22, 202 * PI / 180, 1.5 * PI);
            if (sweep * 22 * size / 220 * HeadBounds.Width / 48 >= .25)
                Ellipse(crown, y, 26 - crown, 22, 1.5 * PI, 1.5 * PI + sweep);
            Stroke(color, width);
        }
        Band(ink, 5.8, 0);
        Band(0x218e88, 3.2, -.25);
        Band(0x8cebd6, 1.15, -1);

        void Cup(double x, double width, int side)
        {
            Line(x - side * 1.5, -8.5, x, -4);
            Stroke(ink, 4.3, true);
            Stroke(gold, 2.2);

            cairo_save(canvas);
            cairo_translate(canvas, x, 1.8);
            cairo_rotate(canvas, side * 7 * PI / 180);
            cairo_scale(canvas, side * width, 1);
            void Oval(int rgb, double cx, double cy, double rx, double ry)
            {
                Ellipse(cx, cy, rx, ry);
                Fill(rgb);
            }
            Oval(ink, -1, 0, 10.7, 10.8);
            Oval(0x494463, -2, -.3, 8.3, 9);
            Oval(ink, 1, 0, 9.5, 10.4);
            Oval(0x197571, 1, 0, 8.1, 9);
            Oval(0x46c8b4, 1, -1, 8, 7.9);
            Oval(gold, 1.8, 0, 6.35, 7.05);
            Oval(0x163642, 1.8, 0, 5.15, 5.85);
            Oval(0xcaffef, -2.1, -6.4, 1.65, .8);
            for (int k = -1; k <= 1; k++)
            {
                double h = k == 0 ? 2.35 + 1.6 * beat : .7 + (k < 0 ? 1.65 : 1.1) * beat;
                double u = 1.8 + 2.85 * k;
                Line(u, -h, u, h);
            }
            Stroke(((129 + (int)(126 * beat)) << 16) | ((231 + (int)(13 * beat)) << 8) | (199 - (int)(23 * beat)), 1.65);
            cairo_restore(canvas);
        }

        if (far > .03) Cup(26, .62 * far, 1);
        Cup(-near, .62 + .38 * turn, -1);
        cairo_restore(canvas);
    }
}
