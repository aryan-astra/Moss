using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal static class StudioArt
{
    // Resolve the user's current contrast theme on repaint. Keep the botanical
    // pigments in the illustrations and swatches, never in place of UI text.
    public static bool HighContrast => SystemInformation.HighContrast;
    public static Color Paper => HighContrast ? SystemColors.Window : Color.FromArgb(253, 253, 250);
    public static Color Linen => HighContrast ? SystemColors.Window : Color.FromArgb(239, 245, 235);
    public static Color Pine => HighContrast ? SystemColors.WindowText : Color.FromArgb(27, 78, 62);
    public static Color OnPine => Paper;
    public static Color Ink => HighContrast ? SystemColors.WindowText : Color.FromArgb(32, 54, 47);
    public static Color Muted => HighContrast ? SystemColors.WindowText : Color.FromArgb(81, 100, 93);
    public static Color Line => HighContrast ? SystemColors.WindowText : Color.FromArgb(214, 225, 215);
    public static Color Track => HighContrast ? SystemColors.WindowText : Color.FromArgb(130, 139, 121);
    public static Color Mint => HighContrast ? SystemColors.Window : Color.FromArgb(201, 228, 205);
    public static Color Leaf => HighContrast ? SystemColors.WindowText : Color.FromArgb(64, 109, 74);
    public static Color Lime => HighContrast ? SystemColors.Window : Color.FromArgb(216, 235, 158);
    public static Color Sage => HighContrast ? SystemColors.Window : Color.FromArgb(228, 241, 229);
    public static Color Marigold => HighContrast ? SystemColors.Window : Color.FromArgb(255, 230, 169);
    public enum Face { Body, Strong, Title }

    public static void Prepare(Graphics g, Size size, int width, int height)
    {
        g.ScaleTransform((float)size.Width / width, (float)size.Height / height);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    public static void Label(Graphics g, string text, RectangleF rect, Color color,
        float size, Face face = Face.Body, StringAlignment align = StringAlignment.Near)
    {
        using var font = new Font(face switch
        {
            Face.Title => "Georgia",
            Face.Strong => "Segoe UI Semibold",
            _ => "Segoe UI"
        }, size, face == Face.Title ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        using var fill = new SolidBrush(color);
        using var format = StringFormat.GenericTypographic;
        format.Alignment = align;
        format.LineAlignment = StringAlignment.Center;
        format.FormatFlags = StringFormatFlags.NoWrap;
        format.Trimming = StringTrimming.EllipsisCharacter;
        g.DrawString(text, font, fill, rect, format);
    }

    public static GraphicsPath RoundPath(RectangleF box, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(box.Left, box.Top, d, d, 180, 90);
        path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
        path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
        path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Round(Graphics g, RectangleF box, float radius, Color fill,
        Color edge = default, float weight = 1)
    {
        using var path = RoundPath(box, radius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (edge.IsEmpty) return;
        using var pen = new Pen(edge, weight);
        g.DrawPath(pen, path);
    }

    public static void FocusRing(Graphics g, RectangleF box, float radius, Color color)
    {
        using var path = RoundPath(box, radius);
        using var pen = new Pen(color, 2);
        g.DrawPath(pen, path);
    }

    // A custom pigment may be anything, including either system text color.
    // Choose the higher-contrast ink using relative luminance, not HSL lightness.
    public static Color OnSwatch(Color swatch)
    {
        static double Linear(double c) => c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
        double y = .2126 * Linear(swatch.R / 255d) + .7152 * Linear(swatch.G / 255d) +
            .0722 * Linear(swatch.B / 255d);
        return y > .179 ? Color.Black : Color.White;
    }

    public static void Tick(Graphics g, float x, float y, Color color)
    {
        using var pen = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLines(pen, new PointF[] { new(x - 3.5f, y), new(x - 1, y + 2.5f), new(x + 3.5f, y - 2.5f) });
    }

    // A detached or hidden page has no on-screen hit target. Its cached
    // portraits must not change when the desktop pointer moves.
    public static bool Hover(Control c) => c.Visible && c.FindForm() is { Visible: true } &&
        c.ClientRectangle.Contains(c.PointToClient(Cursor.Position));
}

internal sealed class StudioPage : Panel
{
    private readonly List<(string Title, int Y, Func<string>? Detail)> sections = [];

    public StudioPage(string title, string description)
    {
        AccessibleName = title;
        AccessibleDescription = description;
        DoubleBuffered = true;
        BackColor = Paper;
        AccessibleRole = AccessibleRole.PropertyPage;
    }

    public void Section(string title, int y, Func<string>? detail = null) => sections.Add((title, y, detail));

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 500, 509);
        using var line = new Pen(Line);
        if (sections.Count == 0) g.DrawLine(line, 0, 412, 500, 412);
        foreach (var (text, y, detail) in sections)
        {
            Label(g, text, new(0, y, 245, 26), Ink, 17, Face.Strong);
            if (detail != null)
                Label(g, detail(), new(245, y + 1, 255, 26), Muted, 13, align: StringAlignment.Far);
        }
    }
}

internal sealed class CanaryCoat : Control
{
    private string? color;

    public CanaryCoat()
    {
        SetColor(null);
        AccessibleRole = AccessibleRole.StaticText;
        TabStop = false;
        DoubleBuffered = true;
    }

    public void SetColor(string? hex)
    {
        color = hex;
        AccessibleName = hex == null ? "Canary yellow. Change Ayush's feathers in Looks."
            : $"Custom feathers {hex}. Change the color in Looks.";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 500, 63);
        Round(g, new(1, 1, 498, 58), 10, Linen, Line);
        using var coat = new SolidBrush(color == null ? Color.FromArgb(255, 208, 66) : ColorTranslator.FromHtml(color));
        g.FillEllipse(coat, 15, 13, 34, 34);
        Tick(g, 32, 30, OnSwatch(coat.Color));
        Label(g, color == null ? "Canary yellow" : "Custom feathers", new(62, 6, 400, 23), Ink, 15, Face.Strong);
        Label(g, "Choose a feather color in Looks.", new(62, 28, 420, 23), Muted, 13);
    }
}

internal sealed class HeadphonePreview : CheckBox
{
    public HeadphonePreview()
    {
        Text = "Headphones";
        AccessibleName = "Preview headphones";
        AccessibleDescription = "Try headphones in the studio. Desktop playback controls are in Settings.";
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        AutoSize = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Linen);
        Prepare(g, ClientSize, 42, 42);
        Color ink = Checked ? OnPine : Pine;
        bool hot = Hover(this);
        Round(g, new(1, 1, 40, 40), 12, Checked ? Pine : hot ? Sage : Paper, Checked || hot ? Pine : Line);
        using var pen = new Pen(ink, 1.9f);
        g.DrawArc(pen, 12, 11, 18, 19, 180, 180);
        Round(g, new(11, 19, 6, 10), 2.5f, ink);
        Round(g, new(25, 19, 6, 10), 2.5f, ink);
        if (Focused && ShowFocusCues) FocusRing(g, new(4, 4, 34, 34), 9, ink);
    }
}

internal enum StudioTool { GitHub, Donate, Looks }

internal sealed class StudioShortcut : Button
{
    private readonly StudioTool tool;
    internal string? Address { get; }
    internal int DesignWidth => tool switch { StudioTool.GitHub => 154, StudioTool.Donate => 106, _ => 250 };

    public StudioShortcut(StudioTool tool, string name, string? address = null)
    {
        this.tool = tool;
        Address = address;
        Text = AccessibleName = name;
        if (address != null) AccessibleRole = AccessibleRole.Link;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (Address == null) return;
        try
        {
            using var browser = Process.Start(new ProcessStartInfo(Address) { UseShellExecute = true });
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"Moss couldn't open a browser. Visit {Address}", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int width = DesignWidth;
        g.Clear(tool == StudioTool.Looks ? Paper : Linen);
        Prepare(g, ClientSize, width, 36);
        if (Hover(this)) Round(g, new(1, 1, width - 2, 34), 9, tool == StudioTool.Looks ? Linen : Sage);
        if (tool == StudioTool.Looks)
        {
            Label(g, Text, new(0, 0, 230, 36), Pine, 14, Face.Strong, StringAlignment.Center);
            using var pen = new Pen(Pine, 1.5f);
            g.DrawLines(pen, new Point[] { new(205, 13), new(210, 18), new(205, 23) });
        }
        else
        {
            DrawLinkIcon(g);
            Label(g, Text, new(43, 0, width - 47, 36), Pine, 14, Face.Strong);
        }
        if (Focused && ShowFocusCues) FocusRing(g, new(2, 2, width - 4, 32), 8, Pine);
    }

    // Match the 24-unit GitHub mark and heart in the Android studio.
    private void DrawLinkIcon(Graphics g)
    {
        var state = g.Save();
        g.TranslateTransform(14, 7);
        g.ScaleTransform(.92f, .92f);
        using var path = new GraphicsPath();
        using var ink = new SolidBrush(tool == StudioTool.Donate && !HighContrast ? Color.FromArgb(188, 74, 83) : Pine);
        if (tool == StudioTool.GitHub)
        {
            path.AddArc(1, 1, 22, 22, 71.6f, -323.2f);
            path.AddBezier(8.52f, 22.48f, 9.07f, 22.58f, 9.27f, 22.24f, 9.27f, 21.95f);
            path.AddLine(9.27f, 21.95f, 9.26f, 19.85f);
            path.AddBezier(9.26f, 19.85f, 5.4f, 20.7f, 6f, 18.2f, 4.33f, 16.93f);
            path.AddBezier(4.33f, 16.93f, 3.4f, 16.2f, 5.2f, 15.8f, 6.09f, 17.4f);
            path.AddBezier(6.09f, 17.4f, 7.07f, 19.1f, 8.67f, 18.6f, 9.3f, 18.32f);
            path.AddBezier(9.3f, 18.32f, 9.4f, 17.61f, 9.69f, 17.13f, 10, 16.86f);
            path.AddBezier(10, 16.86f, 7.55f, 16.58f, 4.98f, 15.64f, 4.98f, 11.41f);
            path.AddBezier(4.98f, 11.41f, 4.98f, 10.2f, 5.41f, 9.21f, 6.11f, 8.44f);
            path.AddBezier(6.11f, 8.44f, 6, 8.16f, 5.62f, 7.03f, 6.22f, 5.51f);
            path.AddBezier(6.22f, 5.51f, 6.22f, 5.51f, 7.14f, 5.21f, 9.25f, 6.64f);
            path.AddBezier(9.25f, 6.64f, 11, 6.16f, 13, 6.16f, 14.75f, 6.64f);
            path.AddBezier(14.75f, 6.64f, 16.85f, 5.21f, 17.78f, 5.51f, 17.78f, 5.51f);
            path.AddBezier(17.78f, 5.51f, 18.38f, 7.03f, 18f, 8.16f, 17.89f, 8.44f);
            path.AddBezier(17.89f, 8.44f, 18.59f, 9.21f, 19.02f, 10.2f, 19.02f, 11.41f);
            path.AddBezier(19.02f, 11.41f, 19.02f, 15.65f, 16.43f, 16.57f, 13.98f, 16.85f);
            path.AddBezier(13.98f, 16.85f, 14.37f, 17.19f, 14.72f, 17.87f, 14.72f, 18.9f);
            path.AddLine(14.72f, 18.9f, 14.71f, 21.95f);
            path.AddBezier(14.71f, 21.95f, 14.71f, 22.25f, 14.91f, 22.59f, 15.47f, 22.48f);
        }
        else
        {
            path.AddBezier(12, 21, 12, 21, 2, 15, 2, 8.6f);
            path.AddBezier(2, 8.6f, 2, 2, 9, 1.2f, 12, 6);
            path.AddBezier(12, 6, 15, 1.2f, 22, 2, 22, 8.6f);
            path.AddBezier(22, 8.6f, 22, 15, 12, 21, 12, 21);
        }
        g.FillPath(ink, path);
        g.Restore(state);
    }
}

internal sealed class StudioTab : RadioButton
{
    public int DesignWidth { get; }

    public StudioTab(string title, int width)
    {
        DesignWidth = width;
        Text = AccessibleName = title;
        AccessibleRole = AccessibleRole.PageTab;
        AutoSize = false;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, DesignWidth, 36);
        bool hot = Hover(this);
        Color color = Checked ? Pine : hot ? Ink : Muted;
        if (hot) Round(g, new(1, 0, DesignWidth - 2, 32), 6, Sage);
        if (Checked) Round(g, new(2, 33, DesignWidth - 4, 3), 1.5f, Pine);
        using var brush = new SolidBrush(color);
        using var pen = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var state = g.Save();
        int x = TabIndex == 1 ? 26 : 30;
        g.TranslateTransform(x - 27, -5);
        if (TabIndex == 0)
        {
            g.FillEllipse(brush, 4, 20, 14, 10);
            g.FillEllipse(brush, 0, 17, 4, 6);
            g.FillEllipse(brush, 5, 12, 5, 7);
            g.FillEllipse(brush, 12, 12, 5, 7);
            g.FillEllipse(brush, 18, 17, 4, 6);
        }
        else if (TabIndex == 1)
        {
            g.FillPolygon(brush, new Point[] { new(7, 14), new(19, 21), new(7, 28) });
        }
        else if (TabIndex == 2)
        {
            g.DrawLine(pen, 3, 17, 19, 17);
            g.DrawLine(pen, 3, 26, 19, 26);
            g.FillEllipse(brush, 4, 14, 6, 6);
            g.FillEllipse(brush, 12, 23, 6, 6);
        }
        else if (TabIndex == 3)
        {
            // A paintbrush with a curved bristle tip.
            g.FillPolygon(brush, new Point[] { new(6, 22), new(17, 11), new(20, 13), new(10, 25) });
            using var tip = new GraphicsPath();
            tip.AddBezier(1, 30, 5, 28, 2, 20, 8, 26);
            tip.AddBezier(8, 26, 11, 30, 5, 31, 1, 30);
            g.FillPath(brush, tip);
        }
        else
        {
            g.DrawRectangle(pen, 2, 14, 18, 14);
            g.DrawLines(pen, new Point[] { new(2, 15), new(11, 22), new(20, 15) });
        }
        g.Restore(state);
        Label(g, Text, new(x, 0, DesignWidth - x, 32), color, 15, Face.Strong);
        if (Focused && ShowFocusCues) FocusRing(g, new(2, 2, DesignWidth - 4, 28), 6, Pine);
    }
}

internal abstract class StudioChoice : RadioButton
{
    private readonly int columns;

    protected StudioChoice(string name, int columns = 1)
    {
        this.columns = columns;
        AutoSize = false;
        Cursor = Cursors.Hand;
        Text = AccessibleName = name;
        DoubleBuffered = true;
    }

    // Draw one half of a continuous track, including at fractional DPI.
    protected void Segment(Graphics g, int width, bool second)
    {
        g.Clear(Paper);
        Prepare(g, ClientSize, width, 36);
        Round(g, new(second ? 1 - width : 1, 1, width * 2 - 2, 34), 10, Linen, Line);
        if (Checked || Hover(this)) Round(g, new(3, 3, width - 6, 30), 7, Checked ? Pine : Mint);
        if (Focused && ShowFocusCues) FocusRing(g, new(6, 6, width - 12, 24), 5, Checked ? OnPine : Pine);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (Parent == null || keyData is not (Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End))
            return base.ProcessCmdKey(ref msg, keyData);

        var choices = Parent.Controls.OfType<StudioChoice>().ToArray();
        int index = Array.IndexOf(choices, this);
        // A short last row must not move Up or Down into the next column.
        // Skip disabled items without collapsing their grid positions.
        int column = index % columns;
        int bottom = column + (choices.Length - 1 - column) / columns * columns;
        if (keyData == Keys.Home) index = -1;
        if (keyData == Keys.End) index = choices.Length;
        for (int i = 0; i < choices.Length; i++)
        {
            index = keyData switch
            {
                Keys.Up => index == column ? bottom : index - columns,
                Keys.Down => index == bottom ? column : index + columns,
                Keys.Left or Keys.End => (index + choices.Length - 1) % choices.Length,
                _ => (index + 1) % choices.Length
            };
            var next = choices[index];
            if (!next.Enabled || !next.Visible) continue;
            next.Focus();
            if (!next.Checked) next.PerformClick();
            break;
        }
        return true;
    }
}

internal sealed class GroupChoice : StudioChoice
{
    private readonly int logicalWidth;

    public GroupChoice(string name, int width) : base(name) => logicalWidth = width;

    public GroupChoice(CompanionGroup group, int count, int width) : this(group.ToString(), width)
    {
        AccessibleName = $"{Text}, {count} companions";
        AccessibleDescription = "Use the arrow keys to browse groups, then Tab to choose a pet.";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, logicalWidth, 32);
        bool hot = Hover(this);
        if (Checked || hot)
            Round(g, new(1, 1, logicalWidth - 2, 30), 15, Checked ? Pine : Linen);
        Label(g, Text, new(0, 0, logicalWidth, 32), Checked ? OnPine : Ink, 15, Face.Strong, StringAlignment.Center);
        if (Focused && ShowFocusCues) FocusRing(g, new(4, 4, logicalWidth - 8, 24), 12, Checked ? OnPine : Pine);
    }
}

internal sealed class RenderChoice : StudioChoice
{
    private readonly bool sculpted;

    public RenderChoice(bool sculpted) : base(sculpted ? "Sculpted 3D" : "Live 2D")
    {
        this.sculpted = sculpted;
        AccessibleDescription = sculpted
            ? "Show shaded models in Studio and on your desktop. Use the arrows to compare with Live 2D."
            : "Show illustrations in Studio and on your desktop. Use the arrows to compare with Sculpted 3D.";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Segment(g, 130, sculpted);
        using var pen = new Pen(Checked ? Marigold : Leaf, 1.6f) { LineJoin = LineJoin.Round };
        if (sculpted)
        {
            g.DrawPolygon(pen, new Point[] { new(22, 9), new(30, 13), new(30, 22), new(22, 27),
                new(14, 22), new(14, 13) });
            g.DrawLines(pen, new Point[] { new(14, 13), new(22, 18), new(30, 13) });
            g.DrawLine(pen, 22, 18, 22, 27);
        }
        else
        {
            g.DrawPolygon(pen, new Point[] { new(37, 9), new(46, 15), new(37, 21), new(28, 15) });
            g.DrawLines(pen, new Point[] { new(28, 20), new(37, 26), new(46, 20) });
        }
        Label(g, Text, new(sculpted ? 37 : 53, 0, 88, 36), Checked ? OnPine : Ink, 15, Face.Strong);
    }
}

internal sealed class StyleChoice : StudioChoice
{
    private readonly bool anime;

    public StyleChoice(bool anime) : base(anime ? "Anime" : "Original")
    {
        this.anime = anime;
        AccessibleDescription = "Use the arrow keys to change the style of all companions.";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Segment(g, 110, anime);
        g.TranslateTransform(anime ? 6 : 2, 0);
        using var ink = new SolidBrush(Checked ? Marigold : Leaf);
        if (anime)
        {
            g.FillPolygon(ink, new Point[] { new(22, 10), new(24, 16), new(29, 18), new(24, 20),
                new(22, 26), new(20, 20), new(15, 18), new(20, 16) });
            g.FillEllipse(ink, 28, 10, 4, 4);
        }
        else
        {
            using var leaf = new GraphicsPath();
            leaf.AddBezier(15, 23, 12, 13, 21, 13, 28, 10);
            leaf.AddBezier(28, 10, 27, 21, 24, 25, 15, 23);
            g.FillPath(ink, leaf);
            using var stem = new Pen(ink, 1.6f);
            g.DrawLine(stem, 13, 26, 18, 20);
        }
        Label(g, Text, new(37, 0, 65, 36), Checked ? OnPine : Ink, 15, Face.Strong);
    }
}

internal sealed class ChoiceTile : StudioChoice
{
    private readonly Dictionary<(bool Anime, bool Sculpted), Bitmap> portraits = [];
    private readonly Func<Bitmap>? render;
    private (bool Anime, bool Sculpted) style;
    private int softness;
    private readonly Coat coat;
    private readonly int cardWidth, cardHeight;

    public ChoiceTile(Companion pet, Func<Bitmap> render, int columns, int width, int height)
        : base(pet.Name, columns)
    {
        this.render = render;
        cardWidth = width;
        cardHeight = height;
        AccessibleDescription = $"{Roster.Home(pet.Pet)}. Use the arrow keys to choose a companion.";
    }

    public ChoiceTile(string name, Bitmap portrait, int columns = 1, int width = 80, int height = 110)
        : base(name, columns)
    {
        portraits.Add(style, portrait);
        cardWidth = width;
        cardHeight = height;
    }

    public ChoiceTile(string name, Coat coat) : base(name) => this.coat = coat;

    public static unsafe Bitmap Portrait(PetRenderer renderer, Preferences options)
    {
        // Preserve fine outlines and eye highlights on high-DPI displays.
        const float scale = 1.2f;
        var pose = options switch
        {
            { Pet: Species.Aviator, Guest: true } => Choreography.Preview(Act.Left, .2f, .32f),
            { Pet: Species.Cat or Species.BlackCat, Sculpted: false, Guest: false } =>
                Choreography.Preview(Act.Idle, .35f, PetScene.InitialHeading),
            _ => Choreography.Preview(Act.Idle, .35f, .44f)
        };
        // Gallery cards always show each pet's own palette. Custom looks are
        // rendered on the stage and should never enter the style cache.
        var frame = renderer.Render(options with { Coat = Coat.Natural, CoatColor = null, EyeColor = null,
            EarColor = null, EarSize = 1, EyeSize = 1, Outfit = Outfit.None, Mittens = false,
            Thread = ThreadColor.Pine, ReducedMotion = false, Effects = false, Outline = false },
            pose, scale);
        // The renderer's hit bounds deliberately exclude the shadow. Measure
        // the finished square once per cached tile so the full fade survives.
        var full = new Rectangle(Point.Empty, frame.Size);
        var data = frame.LockBits(full, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        Rectangle crop;
        try
        {
            var pixels = new ReadOnlySpan<uint>((void*)data.Scan0, frame.Width * frame.Height);
            crop = LiveFrame.Measure(pixels, frame.Width);
        }
        finally { frame.UnlockBits(data); }
        crop.Inflate(2, 2);
        crop.Intersect(full);
        return frame.Clone(crop, frame.PixelFormat);
    }

    public void SetStyle(Preferences value)
    {
        if (render == null) return;
        var next = (value.Anime, value.Sculpted);
        if (value.Sculpted && softness != value.Softness)
        {
            // Keep one crop per style, even after dragging through every slider value.
            softness = value.Softness;
            if (portraits.Remove((false, true), out var original)) original.Dispose();
            if (portraits.Remove((true, true), out var anime)) anime.Dispose();
        }
        else if (style == next) return;
        style = next;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        // ButtonBase may skip background painting when it owns the buffer.
        // Clear it before drawing the rounded card or transparent swatch.
        g.Clear(Paper);
        bool focus = Focused && ShowFocusCues;
        bool hot = Hover(this);
        // Render only when the tile first becomes visible in a given style.
        // A style change on a hidden page or group costs no artwork.
        if (!portraits.TryGetValue(style, out var portrait) && render != null)
            portraits.Add(style, portrait = render());
        int h = portrait == null ? 63 : cardHeight;
        int width = portrait == null ? 75 : cardWidth;
        Prepare(g, ClientSize, width, h);
        if (portrait != null)
        {
            if (Checked || hot)
                Round(g, new(1.5f, 1.5f, width - 3, h - 3), 16, Checked ? Sage : Linen,
                    HighContrast ? Ink : default);
            float space = h - 24;
            float fit = Math.Min((width - 14f) / portrait.Width, (space - 9) / portrait.Height);
            var w = fit * portrait.Width;
            var height = fit * portrait.Height;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(portrait, (width - w) / 2, (space - height) / 2 + 1, w, height);
            if (Checked)
            {
                using var brush = new SolidBrush(Pine);
                g.FillEllipse(brush, width - 24, 7, 16, 16);
                Tick(g, width - 16, 15, Marigold);
            }
        }
        else
        {
            Color color = coat switch
            {
                Coat.Midnight => Color.FromArgb(48, 41, 57),
                Coat.Ginger => Color.FromArgb(226, 131, 53),
                Coat.Snow => Color.FromArgb(239, 236, 226),
                Coat.Cocoa => Color.FromArgb(137, 86, 59),
                Coat.Mist => Color.FromArgb(145, 171, 179),
                _ => Color.FromArgb(174, 195, 114)
            };
            using var brush = new SolidBrush(color);
            using var border = new Pen(HighContrast ? Ink : Color.FromArgb(70, Ink));
            g.FillEllipse(brush, 24, 5, 27, 27);
            if (coat == Coat.Natural)
            {
                using var gold = new SolidBrush(Color.FromArgb(246, 188, 103));
                using var sand = new SolidBrush(Color.FromArgb(255, 229, 174));
                g.FillPie(gold, 24, 5, 27, 27, -90, 120);
                g.FillPie(sand, 24, 5, 27, 27, 30, 120);
            }
            g.DrawEllipse(border, 24, 5, 27, 27);
            if (Checked || hot)
            {
                using var ring = new Pen(Checked ? Leaf : Track, 2);
                g.DrawEllipse(ring, 20.5f, 1.5f, 34, 34);
                if (Checked) Tick(g, 37.5f, 18.5f, OnSwatch(color));
            }
        }
        float labelSize = portrait == null || Text.Length > 13 && width < 145 ? 13 : 14;
        Label(g, Text, new(2, h - 27, width - 4, 22), Checked ? Pine : Ink, labelSize, Checked ? Face.Strong : Face.Body, StringAlignment.Center);
        if (focus) FocusRing(g, new(5, 5, width - 10, h - 11), 6, Ink);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var cached in portraits.Values) cached.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal sealed class StudioSwitch : CheckBox
{
    public StudioSwitch(string name)
    {
        AccessibleName = Text = name;
        AutoSize = false;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 229, 40);
        Label(g, Text, new(0, 0, 177, 40), Enabled ? Ink : Muted, 15);
        bool hot = Enabled && Hover(this);
        var edge = !Enabled ? Line : Checked ? (hot ? Pine : Leaf) : (hot ? Muted : Track);
        Round(g, new(187, 10, 36, 20), 10, Checked ? edge : Linen, edge, 1.5f);
        using var knob = new SolidBrush(Checked ? OnPine : edge);
        g.FillEllipse(knob, Checked ? 206 : 190, 13, 14, 14);
        if (Checked) Tick(g, 213, 20, Leaf);
        if (Focused && ShowFocusCues) FocusRing(g, new(183, 6, 44, 28), 14, Pine);
    }
}

internal sealed class StudioSlider : Control
{
    private const int Start = 109, End = 431;
    private readonly int min, max;
    private readonly string unit;
    private readonly Action<int> changed;
    private int value;

    public StudioSlider(string name, int min, int max, string unit, Action<int> changed)
    {
        this.min = min;
        this.max = max;
        this.unit = unit;
        this.changed = changed;
        AccessibleRole = AccessibleRole.Slider;
        AccessibleName = Text = name;
        AccessibleDescription = $"Use the arrow keys to adjust between {min}{unit} and {max}{unit}. " +
            "Page Up and Page Down change by ten. Home and End jump to the limits.";
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        TabStop = true;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => value;
        set
        {
            if (this.value == value) return;
            this.value = value;
            Invalidate();
            if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
        }
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new SliderAccessibility(this);

    private sealed class SliderAccessibility(StudioSlider owner) : ControlAccessibleObject(owner)
    {
        public override string? Value
        {
            get => $"{owner.value}{owner.unit}";
            set
            {
                var text = value.AsSpan().Trim();
                var suffix = owner.unit.AsSpan().Trim();
                if (text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) text = text[..^suffix.Length];
                if (int.TryParse(text, out var n)) owner.SetValue(n);
            }
        }
    }

    private void SetValue(int n)
    {
        if (!Enabled) return;
        var next = Math.Clamp(n, min, max);
        if (next != Value) changed(next);
    }

    private void Seek(int x) => SetValue(min +
        (int)MathF.Round((x * 500f / Width - Start) / (End - Start) * (max - min)));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        Capture = e.X * 500f / Width is >= Start - 10 and <= End + 10;
        if (Capture) Seek(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Capture && e.Button == MouseButtons.Left) Seek(e.X);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Focused && Enabled)
        {
            SetValue(Value + Math.Sign(e.Delta));
            if (e is HandledMouseEventArgs wheel) wheel.Handled = true;
        }
        base.OnMouseWheel(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        int? next = keyData switch
        {
            Keys.Left or Keys.Down => Value - 1,
            Keys.Right or Keys.Up => Value + 1,
            Keys.PageUp => Value + 10,
            Keys.PageDown => Value - 10,
            Keys.Home => min,
            Keys.End => max,
            _ => null
        };
        if (!next.HasValue) return base.ProcessCmdKey(ref msg, keyData);
        SetValue(next.Value);
        return true;
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        // Fit both 34 and 40 DIP rows without flattening text or thumb circles.
        int row = Math.Max(1, (int)MathF.Round(500f * ClientSize.Height / Math.Max(1, ClientSize.Width)));
        Prepare(g, ClientSize, 500, row);
        g.TranslateTransform(0, (row - 40) / 2f);
        Label(g, Text, new(0, 0, 102, 40), Enabled ? Ink : Muted, 15);
        Label(g, $"{Value}{unit}", new(441, 0, 59, 40), Enabled ? Pine : Muted, 15, Face.Strong, StringAlignment.Far);
        g.TranslateTransform(0, 2);
        float x = Start + (End - Start) * (float)(Value - min) / (max - min);
        using var bed = new Pen(Enabled ? Track : Line, 3) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var bar = new Pen(Enabled ? Leaf : Line, 5) { StartCap = LineCap.Round };
        g.DrawLine(bed, Start, 18, End, 18);
        g.DrawLine(bar, Start, 18, x, 18);
        if (Enabled && (Hover(this) || Focused))
        {
            using var halo = new SolidBrush(Color.FromArgb(44, Leaf));
            g.FillEllipse(halo, x - 13, 5, 26, 26);
        }
        using var pen = new Pen(Enabled ? Pine : Line, 2.5f);
        using var thumb = new SolidBrush(Paper);
        g.FillEllipse(thumb, x - 8, 10, 16, 16);
        g.DrawEllipse(pen, x - 8, 10, 16, 16);
        if (Focused && ShowFocusCues)
        {
            using var ring = new Pen(Ink, 2);
            g.DrawEllipse(ring, x - 13, 5, 26, 26);
        }
    }
}
