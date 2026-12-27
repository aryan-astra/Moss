using System.Drawing.Drawing2D;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed partial class StudioForm
{
    private WardrobePage AddWardrobe()
    {
        var page = new WardrobePage();
        Place(looks, page, 0, 46, Content, 458);
        var clothing = Row("Outfit", 35, Content, 100);
        foreach (var item in Enum.GetValues<Outfit>())
        {
            var card = new WardrobeCard(item);
            card.Click += (_, _) => Apply(options with { Outfit = item });
            Place(clothing, card, (int)item * 127, 0, 119, 100);
            bindings.Add(value =>
            {
                card.Checked = card.TabStop = value.Outfit == item;
                card.SetThread(value.Thread);
            });
        }

        var colors = Row("Thread color", 176, 255, 64);
        foreach (var color in Enum.GetValues<ThreadColor>())
        {
            var swatch = new ThreadSwatch(color);
            swatch.Click += (_, _) => Apply(options with { Thread = color });
            Place(colors, swatch, (int)color * 51, 0, 51, 64);
            bindings.Add(value => swatch.Checked = swatch.TabStop = color == value.Thread);
        }

        var mittens = new StudioSwitch("Matching mittens")
        {
            AccessibleDescription = "Wear mittens in the selected thread color, with or without an outfit."
        };
        mittens.Click += (_, _) => Apply(options with { Mittens = mittens.Checked });
        Place(page, mittens, 271, 186, 229, 40);
        bindings.Add(value => mittens.Checked = value.Mittens);

        var homes = Row("Home decorations", 288, Content, 126);
        foreach (var style in Enum.GetValues<HomeDecor>())
        {
            var card = new WardrobeCard(style);
            card.Click += (_, _) => Apply(options with { Decor = style });
            Place(homes, card, (int)style * 127, 0, 119, 126);
            bindings.Add(value =>
            {
                card.Checked = card.TabStop = value.Decor == style;
                card.SetHome(value.Pet);
            });
        }
        bindings.Add(value => page.SetHome(value.Pet));
        return page;

        Panel Row(string name, int y, int width, int height)
        {
            var row = new Panel { AccessibleName = name, AccessibleRole = AccessibleRole.Grouping };
            Place(page, row, 0, y, width, height);
            return row;
        }
    }
}

internal sealed class LookSection(string name, bool right) : StudioChoice(name)
{
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 169, 36);
        Round(g, new(right ? -168 : 1, 1, 336, 34), 12, Linen, Line);
        if (Checked || Hover(this)) Round(g, new(3, 3, 163, 30), 10, Checked ? Pine : Mint);
        Label(g, Text, new(3, 0, 163, 36), Checked ? OnPine : Ink, 15, Face.Strong, StringAlignment.Center);
        if (Focused && ShowFocusCues) FocusRing(g, new(6, 6, 157, 24), 7, Checked ? OnPine : Pine);
    }
}

internal sealed class WardrobePage : Panel
{
    private string home = "";

    public WardrobePage()
    {
        AccessibleName = "Outfits and home";
        AccessibleRole = AccessibleRole.PropertyPage;
        DoubleBuffered = true;
        BackColor = Paper;
    }

    internal void SetHome(Species pet)
    {
        string next = Roster.Home(pet);
        if (next == home) return;
        home = next;
        AccessibleDescription = $"Choose an outfit for all companions and decorate the {home}.";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 500, 458);
        Label(g, "Outfit", new(0, 0, 160, 32), Ink, 22, Face.Title);
        Label(g, "For all companions", new(175, 3, 323, 27), Muted, 15, align: StringAlignment.Far);
        Label(g, "Thread color", new(0, 146, 126, 27), Ink, 17, Face.Strong);
        using var line = new Pen(Line);
        g.DrawLine(line, 113, 160, 500, 160);
        Label(g, "Home", new(0, 251, 120, 32), Ink, 22, Face.Title);
        Label(g, home, new(130, 253, 368, 29), Muted, 15, align: StringAlignment.Far);
        Label(g, "Choose “Build a home” in Play to see it on your desktop.",
            new(0, 422, 500, 26), Muted, 14);
    }
}

internal sealed class ThreadSwatch(ThreadColor thread) : StudioChoice(thread.ToString())
{
    // Match the five primary wool colors in the Live and Sculpted artists.
    internal static Color Wool(ThreadColor color) => color switch
    {
        ThreadColor.Berry => Color.FromArgb(222, 74, 104),
        ThreadColor.Honey => Color.FromArgb(238, 145, 42),
        ThreadColor.Sky => Color.FromArgb(72, 142, 218),
        ThreadColor.Plum => Color.FromArgb(152, 97, 191),
        _ => Color.FromArgb(39, 135, 114)
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 51, 64);
        var wool = Wool(thread);
        using var brush = new SolidBrush(wool);
        g.FillEllipse(brush, 10, 5, 31, 31);
        using var ring = new Pen(Checked ? Pine : Hover(this) ? Leaf : Paper, Checked ? 2 : 1);
        g.DrawEllipse(ring, 7, 2, 37, 37);
        if (Checked) Tick(g, 25.5f, 20.5f, OnSwatch(wool));
        Label(g, Text, new(0, 40, 51, 22), Checked ? Pine : Ink, 13, Checked ? Face.Strong : Face.Body,
            StringAlignment.Center);
        if (Focused && ShowFocusCues) FocusRing(g, new(1, 1, 49, 62), 10, Pine);
    }
}

internal static class ClothingArt
{
    internal static void Draw(Graphics g, Outfit item, Color wool)
    {
        using var edge = new Pen(Color.FromArgb(44, 51, 58), 2.2f)
            { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var cotton = new SolidBrush(Color.FromArgb(255, 242, 213));
        using var trim = new Pen(cotton, 3);
        using var fill = new LinearGradientBrush(new Rectangle(0, 10, 119, 56),
            ControlPaint.Light(wool, .28f), ControlPaint.Dark(wool, .06f), 78f);
        if (item == Outfit.None)
        {
            using var hanger = new Pen(Leaf, 3.5f) { LineJoin = LineJoin.Round, EndCap = LineCap.Round };
            g.DrawBezier(hanger, 53, 22, 54, 6, 78, 17, 61, 28);
            g.DrawLine(hanger, 61, 28, 61, 34);
            using var frame = new GraphicsPath();
            frame.AddBezier(60, 32, 54, 32, 31, 46, 30, 49);
            frame.AddBezier(30, 49, 28, 54, 32, 55, 36, 55);
            frame.AddLine(36, 55, 84, 55);
            frame.AddBezier(84, 55, 88, 55, 92, 54, 90, 49);
            frame.AddBezier(90, 49, 89, 46, 66, 32, 60, 32);
            g.DrawPath(hanger, frame);
        }
        else if (item == Outfit.Scarf)
        {
            Point[] tail = [new(53, 27), new(68, 27), new(81, 53), new(68, 59)];
            g.FillPolygon(fill, tail);
            g.DrawPolygon(edge, tail);
            g.DrawLine(trim, 67, 52, 76, 48);
            Point[] front = [new(48, 26), new(64, 28), new(54, 61), new(38, 57)];
            g.FillPolygon(fill, front);
            g.DrawPolygon(edge, front);
            g.DrawLine(trim, 42, 51, 54, 54);
            for (int i = 0; i < 4; i++) g.DrawLine(edge, 40 + i * 4, 58 + i, 39 + i * 4, 61 + i);
            using var loop = RoundPath(new(34, 15, 52, 22), 10);
            g.FillPath(fill, loop);
            g.DrawPath(edge, loop);
            g.DrawBezier(trim, 38, 23, 51, 28, 68, 28, 82, 23);
            g.FillEllipse(fill, 46, 24, 17, 16);
            g.DrawEllipse(edge, 46, 24, 17, 16);
        }
        else
        {
            bool knit = item == Outfit.Sweater;
            using var shirt = new GraphicsPath();
            shirt.AddBezier(51, 15, 55, 21, 65, 21, 69, 15);
            shirt.AddLines(knit
                ? new Point[] { new(69, 15), new(81, 21), new(94, 47), new(84, 52), new(77, 39) }
                : new Point[] { new(69, 15), new(82, 21), new(93, 34), new(83, 41), new(77, 35) });
            shirt.AddBezier(77, 39, 76, 45, 80, 58, 76, 60);
            shirt.AddBezier(76, 60, 66, 62, 54, 62, 44, 60);
            shirt.AddBezier(44, 60, 40, 58, 44, 45, 43, 39);
            shirt.AddLines(knit
                ? new Point[] { new(43, 39), new(36, 52), new(26, 47), new(39, 21), new(51, 15) }
                : new Point[] { new(43, 35), new(37, 41), new(27, 34), new(38, 21), new(51, 15) });
            g.FillPath(fill, shirt);
            g.DrawBezier(trim, 49, 17, 54, 26, 66, 26, 71, 17);
            if (knit)
            {
                for (int i = 49; i <= 71; i += 11)
                    g.FillPolygon(cotton, new Point[] { new(i, 32), new(i + 4, 38), new(i, 44), new(i - 4, 38) });
                for (int i = 47; i <= 73; i += 5) g.DrawLine(trim, i, 54, i, 58);
                g.DrawLine(trim, 30, 43, 37, 47);
                g.DrawLine(trim, 83, 47, 90, 43);
            }
            else
            {
                trim.Width = 5;
                g.DrawLine(trim, 43, 36, 77, 36);
                g.DrawLine(trim, 43, 48, 77, 48);
                using var heart = new GraphicsPath();
                heart.AddBezier(67, 41, 53, 33, 64, 26, 67, 32);
                heart.AddBezier(67, 32, 70, 26, 81, 33, 67, 41);
                using var patch = new SolidBrush(Color.FromArgb(255, 205, 94));
                g.FillPath(patch, heart);
                g.DrawPath(edge, heart);
            }
            g.DrawPath(edge, shirt);
        }
    }
}

internal sealed class WardrobeCard : StudioChoice
{
    private readonly Outfit? outfit;
    private readonly HomeDecor decor;
    private Species? species;
    private ThreadColor thread;
    private Bitmap? home;

    internal WardrobeCard(Outfit item) : base(item == Outfit.Tee ? "T-shirt" : item.ToString())
    {
        outfit = item;
        AccessibleDescription = item == Outfit.None ? "Take off the outfit and keep the mitten setting."
            : "Use the arrow keys to choose an outfit.";
    }

    internal WardrobeCard(HomeDecor style) : base(style.ToString()) => decor = style;

    internal void SetThread(ThreadColor next)
    {
        if (thread == next) return;
        thread = next;
        Invalidate();
    }

    internal void SetHome(Species next)
    {
        if (species == next) return;
        species = next;
        AccessibleDescription = $"{Text} decorations for {Roster.Home(next)}.";
        home?.Dispose();
        home = null;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        int height = outfit.HasValue ? 100 : 126;
        Prepare(g, ClientSize, 119, height);
        bool hot = Hover(this);
        Round(g, new(1, 1, 117, height - 2), 13, Checked ? Sage : hot ? Linen : Paper,
            Checked ? Pine : hot ? Leaf : Line, Checked ? 2 : 1);
        if (outfit is { } item)
            ClothingArt.Draw(g, item, ThreadSwatch.Wool(thread));
        else if (species is { } pet)
        {
            // Render the actual shelter only when this section is visible.
            // Preserve native resolution across monitor changes.
            int width = Math.Max(1, (int)Math.Round(Width * 96d / 119));
            if (home?.Width != width)
            {
                home?.Dispose();
                home = CottageArt.Preview(pet, decor, width);
            }
            g.DrawImage(home, new Rectangle(12, 5, 96, 88));
        }
        Label(g, Text, new(4, height - 32, 111, 26), Checked ? Pine : Ink, 15, Face.Strong,
            StringAlignment.Center);
        if (Checked)
        {
            using var badge = new SolidBrush(Pine);
            g.FillEllipse(badge, 92, 8, 18, 18);
            Tick(g, 101, 17, OnPine);
        }
        if (Focused && ShowFocusCues) FocusRing(g, new(5, 5, 109, height - 10), 9, Pine);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) home?.Dispose();
        base.Dispose(disposing);
    }
}
