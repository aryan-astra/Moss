using System.Drawing.Drawing2D;
using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

internal sealed class LampArt : IDisposable
{
    public const int Extent = 61;
    readonly GlassBulb bulb = new();
    readonly Pen core = CordPen(0x372728, 4.9f);
    readonly Pen jute = CordPen(0x96552c, 3.6f);
    readonly Pen caramel = CordPen(0xd8944b, 1.67f);
    readonly Pen straw = CordPen(0xffdda0, 1.02f);
    readonly GraphicsPath under = new(), over = new();
    readonly PointF[] center = new PointF[PullCord.Links + 1];

    static Pen CordPen(int color, float thickness) =>
        new(Color.FromArgb(255, Color.FromArgb(color)), thickness)
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        };

    public void Draw(Graphics g, PullCord cord, float heat, bool hover)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var p = cord.Center;
        if (heat > .005f) Aura(g, p, Extent - 2, heat);
        Braid(g, cord.Points);
        Mount(g, 0, 13, false, 0, false);
        Mount(g, PullCord.Dock.X, 38, true, heat, cord.Held && cord.NearMagnet);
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

    // Two interleaved plies follow arc length, so the pitch stays constant
    // as the cord slides out. Batch all the stitches into two strokes.
    void Braid(Graphics g, ReadOnlySpan<Vector2> rope)
    {
        under.Reset();
        over.Reset();
        float next = 0;
        for (int i = 0; i < rope.Length; i++)
        {
            center[i] = (PointF)rope[i];
            if (i == 0) continue;
            var along = rope[i] - rope[i - 1];
            float d = along.Length();
            if (d < .001f) continue;
            along /= d;
            Vector2 side = new(-along.Y, along.X);
            for (; next < d; next += 4.25f)
            {
                Vector2 a = rope[i - 1] + along * next;
                Vector2 b = a + along * 1.77f;
                under.StartFigure();
                under.AddLine((PointF)(a - 1.37f * side), (PointF)b);
                over.StartFigure();
                over.AddLine((PointF)(a + 1.25f * side + .65f * along), (PointF)(b + .65f * along));
            }
            next -= d;
        }
        g.DrawLines(core, center);
        g.DrawLines(jute, center);
        g.DrawPath(caramel, under);
        g.DrawPath(straw, over);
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
        jute.Dispose();
        caramel.Dispose();
        straw.Dispose();
        under.Dispose();
        over.Dispose();
        bulb.Dispose();
    }
}
