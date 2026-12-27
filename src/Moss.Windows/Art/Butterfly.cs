using System.Drawing.Drawing2D;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class ToyArt
{
    static void Butterfly(Graphics g, ToyPose pose, float t)
    {
        var black = Color.FromArgb(39, 29, 38);
        using var velvet = new SolidBrush(black);
        using var rim = Line(black, 2.65f);
        using var vein = Line(black, .84f);
        using var outline = Line(Paper, 4.4f);
        using var glint = Line(Color.FromArgb(255, 228, 148), .7f);
        using var fore = new GraphicsPath();
        fore.AddBezier(.5f, -2, 6, -13, 19, -21, 24, -21);
        fore.AddBezier(24, -21, 28, -21, 25, -10, 23, -7);
        using var leadingEdge = (GraphicsPath)fore.Clone();
        fore.AddBezier(23, -7, 20, -2, 15, 1, 10, 2);
        fore.AddBezier(10, 2, 5, 3, 3, 2, .5f, -2);
        using var hind = new GraphicsPath();
        hind.AddBezier(1, -1, 9, -5, 21, -5, 20, 4);
        hind.AddBezier(20, 4, 19.8f, 7, 18, 11, 15, 12);
        hind.AddBezier(15, 12, 13, 15, 11, 16, 8, 15);
        hind.AddBezier(8, 15, 4, 16, 2, 10, 1, -1);
        using var silk = new LinearGradientBrush(new PointF(4, -1), new PointF(21, -18),
            Color.FromArgb(191, 58, 24), Color.FromArgb(255, 187, 51));
        using var amber = new LinearGradientBrush(new PointF(5, 1), new PointF(14, 14),
            Color.FromArgb(146, 50, 29), Color.FromArgb(255, 175, 46));
        using var tip = new GraphicsPath();
        tip.AddBezier(14, -17, 19, -20, 25, -24, 26, -19);
        tip.AddBezier(26, -19, 25.6f, -9, 21, -4, 19, -3);
        tip.AddBezier(19, -3, 18, -10, 19, -12, 14, -17);

        // Project two wing pairs hinged along the thorax. The hindwings lag
        // the forewings slightly and the inside wing folds deeper in a bank.
        float phase = 37 * t + 1.15f * Sin(4.5f * t);
        float bank = pose.ReducedMotion ? 0 : pose.Rotation + (pose.Held ? .05f * Sin(3 * t) : 0);
        g.RotateTransform(180 / PI * bank);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int pair = 0; pair <= 1; ++pair)
            {
                float stroke = Sin(phase + pair * .39f);
                float folded = pose.Held ? .95f + .13f * Sin(8 * t) : .76f + .38f * Sin(3 * t);
                float flying = .45f + .73f * stroke + .15f * bank * s;
                float flap = pose.ReducedMotion ? .39f : folded + (flying - folded) * pose.WingOpenness;
                using var projection = new Matrix(s * Cos(flap), -.39f * Sin(flap), 0, 1, 0, 0);
                var state = g.Save();
                g.MultiplyTransform(projection);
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
                    Dot(6, 14); Dot(9, 15); Dot(12.2f, 14.4f); Dot(15.5f, 11.5f);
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
                    g.FillEllipse(Brushes.Orange, 16.1f, -17.5f, 2.4f, 3.6f);
                    g.FillEllipse(Brushes.Orange, 18.2f, -13, 2, 3.2f);
                    g.FillEllipse(Brushes.Ivory, 20, -18, 2.1f, 2.6f);
                    Dot(23.3f, -19.3f); Dot(24.2f, -16); Dot(23.7f, -12.8f);
                    Dot(22.4f, -10); Dot(20.8f, -7.6f); Dot(18.7f, -4.1f);
                    Dot(20.6f, -20); Dot(16, -1.6f); Dot(12, 1);
                }
                g.Restore(state);
            }
        }

        // Tapered abdomen, paired legs and slender clubbed antennae.
        outline.Width = 2.4f;
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * (6 + .65f * Sin(5 * t + s)) - bank * 1.6f;
            g.DrawBezier(outline, 0, -5, 1 * s, -10, 3 * s, -15, x, -17);
            g.DrawBezier(vein, 0, -5, 1 * s, -10, 3 * s, -15, x, -17);
            g.FillEllipse(velvet, x - 1, -18, 2, 2.6f);
            float leg = pose.ReducedMotion ? 0 : 1 - pose.WingOpenness;
            g.DrawBezier(vein, 0, 0, 3 * s, 3, 2 * s, 9, (4 + leg * 2) * s, 10 + leg);
        }
        g.FillEllipse(velvet, -1.55f, 0, 3.1f, 13);
        g.FillEllipse(velvet, -2.35f, -5, 4.7f, 9);
        g.FillEllipse(velvet, -2, -7.5f, 4, 4);
        glint.Width = .6f;
        for (int i = 5; i < 12; i += 2) g.DrawLine(glint, -.85f, i, .85f, i);
        Dot(-.9f, -5.5f); Dot(.9f, -5.5f);

        void Dot(float x, float y) => g.FillEllipse(Brushes.Ivory, x - .67f, y - .67f, 1.34f, 1.34f);
    }
}
