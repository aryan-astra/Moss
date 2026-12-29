using System.Drawing.Drawing2D;
using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

internal sealed class LampArt : IDisposable
{
    public const int Extent = 61;
    readonly GlassBulb bulb = new();
    readonly Pen core = CordPen(0x372728, 4.9f);
    readonly TextureBrush yarn = Weave();
    readonly Matrix map = new();
    readonly PointF[] center = new PointF[PullCord.Links + 1];

    static Pen CordPen(int color, float thickness) =>
        new(Color.FromArgb(255, Color.FromArgb(color)), thickness)
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        };

    public void Draw(Graphics g, PullCord cord, float heat, bool hover,
        float top = float.NegativeInfinity, float bottom = float.PositiveInfinity)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var p = cord.Center;
        if (heat > .005f && p.Y + Extent >= top && p.Y - Extent <= bottom)
            Aura(g, p, Extent - 2, heat);
        Braid(g, cord.Points, top, bottom);
        if (top < 9)
        {
            Mount(g, 0, 13, false, 0, false);
            Mount(g, PullCord.Dock.X, 38, true, heat, cord.Held && cord.NearMagnet);
        }
        if (p.Y + 34 < top || p.Y - 34 > bottom) return;
        bulb.Draw(g, p, cord.Tilt, heat);
        // Only a confirmed light casts an amber glow. A small downward
        // notch invites a pull, closing as the cord reaches its detent.
        if (hover || cord.Tension > 0) PullHint(g, p, cord.Tension);
    }

    static void PullHint(Graphics g, Vector2 center, float tension)
    {
        float y = center.Y + 21 + 3 * tension;
        float x = center.X, width = 4.5f - tension;
        using var edge = CordPen(0x243e40, 3.8f);
        using var inset = CordPen(0xf6fff5, 1.7f);
        Span<PointF> mark = [new(x - width, y), new(x, y + 3.2f * (1 - tension)), new(x + width, y)];
        g.DrawLines(edge, mark);
        g.DrawLines(inset, mark);
    }

    static void Aura(Graphics g, Vector2 center, float radius, float heat)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(center.X - radius, center.Y - radius, radius * 2, radius * 2);
        using var glow = new PathGradientBrush(path);
        var amber = Color.FromArgb(255, 180, 32);
        glow.InterpolationColors = new ColorBlend
        {
            Positions = [0, .23f, .52f, .79f, 1],
            Colors = [Color.FromArgb(0, amber), Color.FromArgb((int)(11 * heat), amber),
                Color.FromArgb((int)(47 * heat), amber), Color.FromArgb((int)(110 * heat), 255, 213, 63),
                Color.FromArgb((int)(207 * heat), 255, 245, 155)]
        };
        g.FillPath(glow, path);
    }

    // Four repeated plies at four samples per logical pixel. A fixed
    // texture keeps the cost independent of the number of stitches paid
    // out during long pulls. The dark outer cord covers the joins.
    const float Pitch = 4.25f;
    static TextureBrush Weave()
    {
        using var tile = new Bitmap(68, 24, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(tile))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(150, 85, 44));
            g.TranslateTransform(0, 12);
            g.ScaleTransform(4, 4);
            using var caramel = CordPen(0xd8944b, 1.67f);
            using var straw = CordPen(0xffdda0, 1.02f);
            for (int i = -1; i <= 4; ++i)
            {
                float x = Pitch * i;
                g.DrawLine(caramel, x, -1.37f, x + 1.77f, 0);
                g.DrawLine(straw, x + .65f, 1.25f, x + 2.42f, 0);
            }
        }
        return new TextureBrush(tile);
    }

    void Braid(Graphics g, ReadOnlySpan<Vector2> rope, float top, float bottom)
    {
        int first = rope.Length, last = 0;
        for (int i = 0; i < rope.Length; ++i)
        {
            center[i] = (PointF)rope[i];
            if (i == 0 || Min(rope[i].Y, rope[i - 1].Y) > bottom + 5 ||
                Max(rope[i].Y, rope[i - 1].Y) < top - 5) continue;
            first = Math.Min(first, i - 1);
            last = i;
        }
        if (first >= last) return;
        g.DrawLines(core, center.AsSpan(first, last - first + 1));
        float phase = 0;
        Span<PointF> face = stackalloc PointF[4];
        for (int i = 1; i <= last; i++)
        {
            var along = rope[i] - rope[i - 1];
            float d = along.Length();
            if (d < .001f) continue;
            if (i > first)
            {
                along /= d;
                Vector2 side = new(-along.Y, along.X);
                // Orient the material with the link, carrying the phase
                // along the entire arc even across cropped windows.
                var start = rope[i - 1] - along * phase - side * 3;
                map.MatrixElements = new(.25f * along.X, .25f * along.Y,
                    .25f * side.X, .25f * side.Y, start.X, start.Y);
                yarn.Transform = map;
                var a = rope[i - 1] - along * .28f;
                var b = rope[i] + along * .28f;
                face[0] = (PointF)(a - 1.8f * side);
                face[1] = (PointF)(a + 1.8f * side);
                face[2] = (PointF)(b + 1.8f * side);
                face[3] = (PointF)(b - 1.8f * side);
                g.FillPolygon(yarn, face);
            }
            phase = (phase + d) % Pitch;
        }
    }

    static void Mount(Graphics g, float x, float width, bool keeper, float heat, bool attracting)
    {
        float left = x - width / 2;
        using var silhouette = new GraphicsPath();
        silhouette.AddLine(left, -2, left + width, -2);
        silhouette.AddArc(left + width - 8, -2, 8, 8, 0, 90);
        silhouette.AddArc(left, -2, 8, 8, 90, 90);
        silhouette.CloseFigure();
        using var metal = new LinearGradientBrush(new RectangleF(left, -2, width, 8),
            Color.FromArgb(87, 111, 106), Color.FromArgb(27, 41, 44), 90);
        using var trim = new Pen(Color.FromArgb(255, 185, 116, 53), 1.15f);
        g.FillPath(metal, silhouette);
        g.DrawLine(trim, left + 2, 1, left + width - 2, 1);
        if (!keeper) return;
        using var lamp = new Pen(attracting ? Color.FromArgb(133, 255, 211)
            : heat > .5f ? Color.FromArgb(255, 219, 105) : Color.FromArgb(145, 164, 159), 1.5f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(lamp, x - 3, 3.6f, x + 3, 3.6f);
    }

    public void Dispose()
    {
        core.Dispose();
        map.Dispose();
        yarn.Dispose();
        bulb.Dispose();
    }
}
