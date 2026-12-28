using System.Drawing.Drawing2D;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

// A lighting study is local to the Studio window. It never changes the pet
// on the desktop or any of the companion's saved appearance fields.
internal sealed class PreviewBackground(string name, Color color) : StudioChoice(name, 6)
{
    internal static readonly (string Name, Color Tint)[] Choices =
    [
        ("Sage", Color.FromArgb(216, 233, 214)), ("Peach", Color.FromArgb(250, 222, 203)),
        ("Sky", Color.FromArgb(205, 227, 245)), ("Lilac", Color.FromArgb(231, 215, 241)),
        ("Butter", Color.FromArgb(251, 232, 176)), ("Meadow", Color.Empty)
    ];

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Linen);
        Prepare(g, ClientSize, 40, 40);
        using var fill = new SolidBrush(color.IsEmpty ? Color.FromArgb(156, 206, 229) : color);
        g.FillEllipse(fill, 9, 9, 22, 22);
        if (color.IsEmpty)
        {
            using var sun = new SolidBrush(Color.FromArgb(255, 236, 164));
            g.FillEllipse(sun, 19, 12, 7, 7);
            using var hill = new SolidBrush(Leaf);
            g.FillPie(hill, 9, 9, 22, 22, 0, 180);
        }
        using var border = new Pen(Color.FromArgb(60, Pine));
        g.DrawEllipse(border, 9, 9, 22, 22);
        if (Checked || Hover(this))
        {
            using var ring = new Pen(Checked ? Pine : Leaf, 1.8f);
            g.DrawEllipse(ring, 6, 6, 28, 28);
        }
        if (Focused && ShowFocusCues) FocusRing(g, new(1, 1, 38, 38), 10, Pine);
    }

    internal static void PaintStage(Graphics g, Color tint)
    {
        g.Clear(Linen);
        using var wash = new LinearGradientBrush(new Rectangle(0, 0, 324, 320), Linen, tint, 90f)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [Linen, tint, tint, Linen],
                Positions = [0, .36f, .74f, 1]
            },
            WrapMode = WrapMode.TileFlipY
        };
        g.FillRectangle(wash, 0, 0, 324, 320);
    }
}
