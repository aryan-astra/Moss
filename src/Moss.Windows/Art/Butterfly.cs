using System.Drawing.Drawing2D;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class ToyArt
{
    static void Butterfly(Graphics g, ToyPose pose, float t)
    {
        var black = Color.FromArgb(31, 25, 34);
        using var velvet = new SolidBrush(black);
        using var rim = Line(black, 2.45f);
        using var vein = Line(black, .82f);
        using var outline = Line(Paper, 4.15f);
        using var glint = Line(Color.FromArgb(190, 255, 235, 153), .64f);
        using var fore = new GraphicsPath();
        fore.AddBezier(.5f, -2, 6, -12, 16, -19.8f, 23.8f, -20.7f);
        fore.AddBezier(23.8f, -20.7f, 27.4f, -21.4f, 25.8f, -11.3f, 23, -7);
        using var leadingEdge = (GraphicsPath)fore.Clone();
        fore.AddBezier(23, -7, 20, -2, 14, .6f, 10, 1.6f);
        fore.AddBezier(10, 1.6f, 6, 2.2f, 2.5f, 1, .5f, -2);
        using var hind = new GraphicsPath();
        hind.AddBezier(1, -1, 9, -6, 21, -5, 20, 4);
        hind.AddBezier(20, 4, 20, 6, 19.5f, 7, 18.5f, 7.8f);
        hind.AddBezier(18.5f, 7.8f, 18.3f, 10, 16.6f, 11.8f, 15, 12);
        hind.AddBezier(15, 12, 14.4f, 14.3f, 12.3f, 14.9f, 11, 14.6f);
        hind.AddBezier(11, 14.6f, 9.8f, 15.7f, 7.4f, 15.5f, 6.3f, 14);
        hind.AddBezier(6.3f, 14, 3.5f, 14, 1.8f, 8, 1, -1);
        using var silk = new LinearGradientBrush(new PointF(0, 2), new PointF(26, -21),
            Color.FromArgb(151, 37, 19), Color.FromArgb(255, 219, 96))
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [Color.FromArgb(139, 40, 20), Color.FromArgb(239, 79, 16),
                    Color.FromArgb(255, 159, 29), Color.FromArgb(255, 224, 105)],
                Positions = [0, .28f, .52f, 1]
            }
        };
        using var amber = new LinearGradientBrush(new PointF(4, -4), new PointF(14, 15),
            Color.FromArgb(148, 39, 17), Color.FromArgb(255, 171, 39));
        using var shade = new SolidBrush(Color.Transparent);
        using var tip = new GraphicsPath();
        tip.AddBezier(13.6f, -16.1f, 18, -19, 24, -22.5f, 25.5f, -19.7f);
        tip.AddBezier(25.5f, -19.7f, 26.4f, -11.7f, 22.4f, -6.2f, 18.1f, -3);
        tip.AddBezier(18.1f, -3, 19.6f, -10, 17, -12.8f, 13.6f, -16.1f);

        // Alternate bursts of wingbeats with brief, open-wing glides. The
        // thorax rises on the downstroke and settles as the wings recover.
        float phase = 31 * t + 1.6f * Sin(4.5f * t);
        float open = pose.ReducedMotion ? 0 : Math.Clamp(pose.WingOpenness, 0, 1);
        float glide = Max(0, Sin(4.5f * t - PI / 2));
        float beat = open * (1 - .85f * glide * glide * glide * glide);
        float bank = pose.ReducedMotion ? 0 : pose.Rotation + (pose.Held ? .05f * Sin(3 * t) : 0);
        float pitch = pose.ReducedMotion ? 0 : Math.Clamp(pose.Velocity.Y / 350, -.5f, .5f);
        // Leave room for the tip to twist without exceeding the catch area.
        g.ScaleTransform(.95f, .95f);
        g.TranslateTransform(0, beat * .82f * Sin(phase - .38f));
        g.RotateTransform(180 / PI * bank);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int pair = 0; pair <= 1; ++pair)
            {
                // The forewings lead. The trailing edge twists with stroke
                // speed, while the inside wing rises further in a bank.
                float cycle = phase - (1 - pair) * .36f + .07f * bank * s;
                float folded = pose.Held ? 1.08f + .12f * Sin(8 * t) : .81f + .34f * Sin(3 * t);
                float flap = pose.ReducedMotion ? .24f :
                    (1 - open) * folded + open * (.28f + .14f * bank * s) + beat * (.16f + .81f * Sin(cycle));
                float lift = Sin(flap);
                float twist = beat * .092f * Cos(cycle);
                using var projection = new Matrix(s * Cos(flap), -(.3f + .12f * pitch) * lift,
                    s * twist, 1 - .08f * lift - .05f * pitch, 0, 0);
                var state = g.Save();
                g.MultiplyTransform(projection);
                // Darken the underside as it turns away from the light.
                float shadow = Math.Clamp(.61f * lift + .15f * s + .2f * (1 - pair), 0, 1);
                shade.Color = Color.FromArgb((int)(128 * shadow), 72, 20, 34);
                if (pair == 0)
                {
                    g.DrawPath(outline, hind);
                    g.FillPath(amber, hind);
                    g.DrawPath(rim, hind);
                    g.DrawBezier(vein, 1, 1, 5, 4, 6, 6, 5.3f, 14);
                    g.DrawBezier(vein, 1, 1, 7, 4, 10, 7, 9, 15);
                    g.DrawBezier(vein, 1, 1, 6, 3, 12, 6, 15, 12);
                    g.DrawBezier(vein, 2, 1, 7, 2, 12, 3, 19, 7);
                    g.DrawBezier(vein, 4, 3, 9, 8, 12, 6, 14, 3.8f);
                    g.DrawBezier(vein, 10, 6, 12, 8, 13, 9, 12, 14);
                    g.DrawBezier(vein, 12, 5.7f, 15, 6, 17, 8, 18, 9);
                    g.DrawBezier(vein, 12, 2, 15, 2, 17, 2, 20, 2);
                    g.DrawBezier(glint, 3, .6f, 7, 5, 11, 11, 11, 13);
                    g.DrawBezier(glint, 6, 1, 9, 2, 14, 6, 16, 8);
                    g.FillPath(shade, hind);
                    Dot(4.4f, 11.9f); Dot(6, 14); Dot(9, 15); Dot(12.2f, 14.4f); Dot(15.5f, 11.5f);
                    Dot(18.1f, 9); Dot(19.4f, 5.9f);
                }
                else
                {
                    g.DrawPath(outline, leadingEdge);
                    g.FillPath(silk, fore);
                    g.DrawPath(rim, fore);
                    g.FillPath(velvet, tip);
                    g.DrawBezier(vein, 1, -1, 7, -8, 10, -12, 16, -16);
                    g.DrawBezier(vein, 1, 0, 8, -2, 13, -5, 18, -12);
                    g.DrawBezier(vein, 1, 1, 8, 2, 14, -2, 20, -6);
                    g.DrawBezier(vein, 10, -3.9f, 9, -7, 12.6f, -9, 11.8f, -12.9f);
                    g.DrawBezier(vein, 11.6f, -10, 14, -10, 16, -12, 18, -14);
                    g.DrawBezier(vein, 11, -8, 14, -9, 16, -10, 19, -11);
                    g.DrawBezier(vein, 13.6f, -7, 15, -6, 18, -7, 20, -8);
                    g.DrawLine(vein, 10.4f, -4.4f, 13.6f, -1.9f);
                    g.DrawLine(glint, 7, -9, 13.7f, -15);
                    g.DrawBezier(glint, 4, -3, 8, -6, 12, -8, 16, -9);
                    g.FillEllipse(Brushes.Orange, 15.8f, -17.1f, 2.3f, 3.3f);
                    g.FillEllipse(Brushes.Orange, 18.4f, -13.3f, 2, 3.1f);
                    g.FillEllipse(Brushes.Gold, 19, -9.2f, 1.3f, 1.8f);
                    g.FillPath(shade, fore);
                    g.FillEllipse(Brushes.Ivory, 20, -18, 2.1f, 2.6f);
                    Dot(23.3f, -19.3f); Dot(24.2f, -16); Dot(23.7f, -12.8f);
                    Dot(22.4f, -10); Dot(20.8f, -7.6f); Dot(18.7f, -4.1f);
                    Dot(20.6f, -20); Dot(16, -1.6f); Dot(12, 1);
                }
                g.Restore(state);
            }
        }

        // Tapered abdomen, paired legs and slender clubbed antennae.
        outline.Width = 2.05f;
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * (5.4f + .6f * Sin(5 * t + s) + .38f * beat * Cos(phase)) - bank * 1.6f;
            float y = -16.8f + .55f * beat * Sin(phase - 1) + pitch;
            g.DrawBezier(outline, 0, -5, 1 * s, -10, 3 * s, -15, x, y);
            g.DrawBezier(vein, 0, -5, 1 * s, -10, 3 * s, -15, x, y);
            g.FillEllipse(velvet, x - .85f, y - 1.1f, 1.7f, 2.4f);
            float leg = pose.ReducedMotion ? 0 : 1 - open;
            g.DrawBezier(vein, 0, 0, 3 * s, 3, 2 * s, 9, (4 + leg * 2) * s, 9 + leg);
        }
        var abdomen = g.Save();
        g.RotateTransform(-8 * bank - 2 * beat * Cos(phase));
        g.ScaleTransform(1, 1 + .08f * pitch);
        g.FillEllipse(velvet, -1.46f, -1, 2.92f, 14);
        glint.Width = .6f;
        for (int i = 5; i < 12; i += 2) g.DrawLine(glint, -.84f, i, .44f, i + .18f);
        g.Restore(abdomen);
        g.FillEllipse(velvet, -2.18f, -5, 4.36f, 9);
        g.FillEllipse(velvet, -2, -7.5f, 4, 4);
        Dot(-1.05f, -6); Dot(1.05f, -6);
        g.DrawBezier(glint, -1.1f, -2.9f, -.8f, -2, -1.3f, -.8f, -.93f, .1f);

        void Dot(float x, float y) => g.FillEllipse(Brushes.Ivory, x - .67f, y - .67f, 1.34f, 1.34f);
    }
}
