using System.Drawing.Drawing2D;
using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class ToyArt
{
    // Truncate each vertex of an icosahedron one third of the way along its
    // five edges. The cuts form the dark pentagons, the gaps the white hexagons.
    readonly record struct PanelCorner(Vector3 Point, Vector3 Midpoint, Vector3 Neighbor);
    static readonly PanelCorner[][] panels = FootballPanels();

    static PanelCorner[][] FootballPanels()
    {
        var vertices = new Vector3[12];
        vertices[0] = Vector3.UnitZ;
        for (int i = 0; i < 5; ++i)
        {
            float a = Tau * i / 5;
            vertices[i + 1] = new Vector3(2 * Sin(a), -2 * Cos(a), 1) / Sqrt(5);
        }
        for (int i = 0; i < 6; ++i) vertices[i + 6] = -vertices[i];

        var result = new PanelCorner[12][];
        for (int i = 0; i < vertices.Length; i++)
        {
            var pole = vertices[i];
            var x = Vector3.Normalize(Vector3.Cross(pole, Vector3.UnitY));
            var y = Vector3.Cross(pole, x);
            // Adjacent vertices have dot product 1/sqrt(5). Order by bearing
            // around the pole so each shared seam ends on the adjacent patch.
            var ring = vertices.Where(v => Vector3.Dot(pole, v) is > 0 and < .9f)
                .OrderBy(v => Atan2(Vector3.Dot(v, y), Vector3.Dot(v, x))).ToArray();
            var rim = result[i] = new PanelCorner[5];
            for (int j = 0; j < 5; j++)
                rim[j] = new(Vector3.Normalize(2 * pole + ring[j]),
                    Vector3.Normalize(4 * pole + ring[j] + ring[(j + 1) % 5]),
                    Vector3.Normalize(pole + 2 * ring[j]));
        }
        return result;
    }

    static void Football(Graphics g, float angle)
    {
        var ball = new RectangleF(-12, -12, 24, 24);
        using var edge = Line(Paper, 4.6f);
        using var outline = Line(Color.FromArgb(27, 36, 54), 1.25f);
        using var leather = new LinearGradientBrush(ball, Color.White, Color.FromArgb(178, 204, 223), 62);
        using var patch = new LinearGradientBrush(ball, Color.FromArgb(66, 81, 102), Color.FromArgb(7, 12, 25), 62);
        g.DrawEllipse(edge, ball);
        g.FillEllipse(leather, ball);

        // A slight view from above lets the panels roll over the horizon.
        // Clamp the hidden portion of each crossing panel to the silhouette.
        var view = Matrix4x4.CreateRotationY(-.18f) * Matrix4x4.CreateRotationZ(angle)
            * Matrix4x4.CreateRotationX(.31f);
        using var joins = new GraphicsPath();
        using var patches = new GraphicsPath();
        var polygon = new PointF[10];
        foreach (var rim in panels)
        {
            bool visible = false;
            for (int i = 0; i < rim.Length; i++)
            {
                var a = Vector3.Transform(rim[i].Point, view);
                var mid = Vector3.Transform(rim[i].Midpoint, view);
                polygon[2 * i] = Project(a);
                polygon[2 * i + 1] = Project(mid);
                visible |= a.Z >= 0 || mid.Z >= 0;
                if (a.Z < 0) continue;
                var b = Vector3.Transform(rim[i].Neighbor, view);
                if (a.Z < b.Z) continue; // draw each shared seam from its nearer end
                if (b.Z < 0) b = Vector3.Normalize(Vector3.Lerp(a, b, a.Z / (a.Z - b.Z)));
                var join = Project(Vector3.Normalize(a + b));
                joins.StartFigure();
                joins.AddLine(polygon[2 * i], join);
                joins.AddLine(join, Project(b));
            }
            if (visible) patches.AddPolygon(polygon);
        }

        using var bevel = Line(Color.FromArgb(174, Color.White), 1.6f);
        using var seam = Line(Color.FromArgb(92, 105, 122), .77f);
        g.DrawPath(bevel, joins);
        g.DrawPath(seam, joins);
        g.DrawPath(bevel, patches);
        g.FillPath(patch, patches);
        seam.Color = Color.FromArgb(28, 37, 51);
        g.DrawPath(seam, patches);
        using var globe = new GraphicsPath();
        globe.AddEllipse(ball);
        using var shading = new PathGradientBrush(globe)
        {
            CenterPoint = new(-4, -5),
            CenterColor = Color.FromArgb(49, 255, 251, 231),
            SurroundColors = [Color.FromArgb(104, 19, 35, 67)]
        };
        g.FillEllipse(shading, ball);
        g.DrawEllipse(outline, ball);
        using var shine = Line(Color.FromArgb(137, Color.White), 1.3f);
        g.DrawArc(shine, -9.5f, -9.5f, 19, 19, 215, 25);
        shine.Color = Color.FromArgb(95, 159, 214, 255);
        shine.Width = .8f;
        g.DrawArc(shine, -10.7f, -10.7f, 21.4f, 21.4f, 26, 64);

        static PointF Project(Vector3 v)
        {
            float r = v.Z >= 0 ? 12 : 12 / Max(.001f, Sqrt(v.X * v.X + v.Y * v.Y));
            return new(v.X * r, v.Y * r);
        }
    }
}
