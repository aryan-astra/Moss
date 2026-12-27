using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal static class StudioArt
{
    public static readonly Color Paper = Color.FromArgb(255, 252, 244);
    public static readonly Color Pine = Color.FromArgb(36, 66, 52);
    public static readonly Color Ink = Color.FromArgb(38, 59, 50);
    public static readonly Color Muted = Color.FromArgb(96, 105, 89);
    public static readonly Color Line = Color.FromArgb(224, 222, 202);
    public static readonly Color Mint = Color.FromArgb(199, 221, 179);
    public static readonly Color Leaf = Color.FromArgb(64, 113, 72);
    public static readonly Color Lime = Color.FromArgb(216, 235, 158);
    public enum Face { Body, Strong, Title }

    public static void Prepare(Graphics g, Size size, int width, int height)
    {
        g.ScaleTransform((float)size.Width / width, (float)size.Height / height);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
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
    private readonly string title, subtitle;
    private readonly int subtitleRight;
    private readonly List<(string Text, int X, int Y, bool Heading, Func<string>? Detail)> labels = [];

    public StudioPage(string title, string subtitle, int subtitleRight = 495)
    {
        this.title = AccessibleName = title;
        this.subtitle = AccessibleDescription = subtitle;
        this.subtitleRight = subtitleRight;
        DoubleBuffered = true;
        BackColor = Paper;
        AccessibleRole = AccessibleRole.PropertyPage;
    }

    public void Section(string title, int y, Func<string>? detail = null) => labels.Add((title, 0, y, true, detail));

    public void Note(string text, int y, int x = 0)
    {
        labels.Add((text, x, y, false, null));
        AccessibleDescription += ". " + text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 500, 509);
        Label(g, title, new(0, 0, 280, 34), Ink, 23, Face.Title);
        Label(g, subtitle, new(subtitleRight - 221, 3, 221, 31), Muted, 14, align: StringAlignment.Far);
        using var line = new Pen(Line);
        foreach (var (text, x, y, heading, detail) in labels)
        {
            if (heading)
            {
                Label(g, text, new(0, y, 145, 26), Ink, 17, Face.Strong);
                using var font = new Font("Segoe UI Semibold", 17, GraphicsUnit.Pixel);
                float left = g.MeasureString(text, font).Width + 10;
                float right = 500;
                if (detail != null)
                {
                    var description = detail();
                    Label(g, description, new(200, y, 295, 26), Leaf, 15, Face.Strong, StringAlignment.Far);
                    right -= g.MeasureString(description, font).Width + 10;
                }
                g.DrawLine(line, left, y + 14, right, y + 14);
            }
            else Label(g, text, new(x, y, 500 - x, 26), Muted, 14);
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
        Round(g, new(1, 1, 498, 58), 12, Color.FromArgb(255, 244, 204), Color.FromArgb(234, 212, 151));
        using var coat = new SolidBrush(color == null ? Color.FromArgb(255, 208, 66) : ColorTranslator.FromHtml(color));
        g.FillEllipse(coat, 15, 13, 34, 34);
        Tick(g, 32, 30, coat.Color.GetBrightness() < .5f ? Paper : Pine);
        Label(g, color == null ? "Canary yellow" : "Custom feathers", new(62, 6, 400, 23), Ink, 16, Face.Strong);
        Label(g, "Ayush uses feather colors from Looks in Live 2D.", new(62, 28, 420, 23), Ink, 14);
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
        g.Clear(Pine);
        Prepare(g, ClientSize, 139, 28);
        Color ink = Checked ? Pine : Paper;
        var fill = Checked ? Lime : Hover(this) ? Color.FromArgb(40, Paper) : Pine;
        Round(g, new(1, 1, 137, 26), 13, fill, Focused && ShowFocusCues ? Paper : Mint,
            Focused && ShowFocusCues ? 2 : 1);
        using var pen = new Pen(ink, 1.8f);
        g.DrawArc(pen, 13, 8, 14, 15, 180, 180);
        Round(g, new(12, 14, 5, 8), 2, ink);
        Round(g, new(23, 14, 5, 8), 2, ink);
        Label(g, Text, new(36, 0, 99, 28), ink, 14, Face.Strong);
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
        Color color = Checked ? Paper : Pine;
        Round(g, new(1, 1, DesignWidth - 2, 34), 10, Checked ? Pine : hot ? Mint : Color.FromArgb(245, 242, 227),
            Checked ? Pine : hot ? Leaf : Line);
        using var brush = new SolidBrush(color);
        using var pen = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var state = g.Save();
        int x = TabIndex switch { 0 => 38, 1 => 34, 2 => 39, _ => 46 };
        g.TranslateTransform(x - 27, -3);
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
        else
        {
            // A paintbrush with a curved bristle tip.
            g.FillPolygon(brush, new Point[] { new(6, 22), new(17, 11), new(20, 13), new(10, 25) });
            using var tip = new GraphicsPath();
            tip.AddBezier(1, 30, 5, 28, 2, 20, 8, 26);
            tip.AddBezier(8, 26, 11, 30, 5, 31, 1, 30);
            g.FillPath(brush, tip);
        }
        g.Restore(state);
        Label(g, Text, new(x, 0, DesignWidth - x, 36), color, 16, Face.Strong);
        if (Focused && ShowFocusCues) Round(g, new(5, 5, DesignWidth - 10, 26), 7, Color.Transparent, color, 1.5f);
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

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        int step = keyData switch
        {
            Keys.Left => -1,
            Keys.Right => 1,
            Keys.Up => -columns,
            Keys.Down => columns,
            _ => 0
        };
        if (step == 0 || Parent == null) return base.ProcessCmdKey(ref msg, keyData);
        var tiles = Parent.Controls;
        var next = (StudioChoice)tiles[(TabIndex + step + tiles.Count) % tiles.Count];
        next.Focus();
        if (!next.Checked) next.PerformClick();
        return true;
    }
}

internal sealed class GroupChoice : StudioChoice
{
    public GroupChoice(CompanionGroup group, int count) : base(group.ToString())
    {
        Count = count;
        AccessibleName = $"{Text}, {count} companions";
        AccessibleDescription = "Use the arrow keys to browse groups, then Tab to choose a pet.";
    }

    private int Count { get; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 94, 32);
        Round(g, new(1, 1, 92, 30), 10, Checked ? Pine : Hover(this) ? Mint : Paper,
            Checked ? Pine : Line);
        Label(g, Text, new(3, 0, 60, 32), Checked ? Paper : Ink, 15, Face.Strong, StringAlignment.Center);
        Label(g, Count.ToString(), new(58, 0, 28, 32), Checked ? Lime : Leaf, 14, Face.Strong,
            StringAlignment.Center);
        if (Focused && ShowFocusCues)
            Round(g, new(4, 4, 86, 24), 8, Color.Transparent, Checked ? Lime : Pine, 1.5f);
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
        g.Clear(Paper);
        Prepare(g, ClientSize, 100, 36);
        // Each button draws its half of the shared track, including at fractional DPI.
        Round(g, new(anime ? -99 : 1, 1, 198, 34), 12, Color.FromArgb(245, 242, 227), Line);
        if (Checked || Hover(this)) Round(g, new(3, 3, 94, 30), 10, Checked ? Pine : Mint);
        using var ink = new SolidBrush(Checked ? Lime : Leaf);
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
        Label(g, Text, new(anime ? 37 : 33, 0, 65, 36), Checked ? Paper : Ink, 14.5f, Face.Strong);
        if (Focused && ShowFocusCues)
            Round(g, new(6, 6, 88, 24), 7, Color.Transparent, Checked ? Lime : Pine, 1.5f);
    }
}

internal sealed class ChoiceTile : StudioChoice
{
    private readonly Dictionary<(bool Anime, bool Sculpted), Bitmap> portraits = [];
    private Bitmap? portrait;
    private readonly Coat coat;
    private readonly int cardWidth, cardHeight;

    public ChoiceTile(string name, Bitmap portrait, int columns = 1, int width = 80, int height = 110)
        : base(name, columns)
    {
        this.portrait = portrait;
        cardWidth = width;
        cardHeight = height;
    }

    public ChoiceTile(string name, Coat coat) : base(name) => this.coat = coat;

    public static Bitmap Portrait(PetRenderer renderer, Preferences options)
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
        // previewed in the meadow and should never enter the style cache.
        var frame = renderer.Render(options with { Coat = Coat.Natural, CoatColor = null, EyeColor = null,
            EarColor = null, EarSize = 1, EyeSize = 1, ReducedMotion = false, Effects = false, Outline = false },
            pose, scale);
        // Copy the silhouette before the renderer reuses its frame for the next pet.
        var bounds = renderer.Bounds;
        // Live bounds exclude the shadow on the ground beneath the idle pose.
        if (renderer.LiveFrame)
            bounds = RectangleF.Union(bounds, new RectangleF(66, 135, 88, 24));
        var crop = Rectangle.Ceiling(new RectangleF(bounds.X * scale, bounds.Y * scale,
            bounds.Width * scale, bounds.Height * scale));
        crop.Inflate(2, 2);
        crop.Intersect(new Rectangle(Point.Empty, frame.Size));
        return frame.Clone(crop, frame.PixelFormat);
    }

    public void SwitchPortrait(PetRenderer renderer, Companion pet, Preferences from, Preferences to)
    {
        // Keep one crop per look, only rendering combinations the user tries.
        var before = (from.Anime, from.Sculpted && !pet.Guest);
        var after = (to.Anime, to.Sculpted && !pet.Guest);
        if (before == after) return;
        portraits.Add(before, portrait!);
        portrait = portraits.Remove(after, out var cached) ? cached : Portrait(renderer, pet.Select(to));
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
        int h = portrait == null ? 63 : cardHeight;
        int width = portrait == null ? 75 : cardWidth;
        Prepare(g, ClientSize, width, h);
        if (portrait != null)
        {
            Round(g, new(1.5f, 1.5f, width - 3, h - 3), 12,
                Checked ? Color.FromArgb(230, 239, 204) : hot ? Color.FromArgb(241, 240, 219) : Color.FromArgb(248, 244, 232),
                Checked ? Leaf : hot ? Mint : Line, Checked ? 2 : 1);
            float space = h - 23;
            float fit = Math.Min((width - 14f) / portrait.Width, (space - 9) / portrait.Height);
            var w = fit * portrait.Width;
            var height = fit * portrait.Height;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(portrait, (width - w) / 2, (space - height) / 2 + 1, w, height);
            if (Checked)
            {
                using var brush = new SolidBrush(Leaf);
                g.FillEllipse(brush, width - 22, 5, 16, 16);
                Tick(g, width - 14, 13, Paper);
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
            using var border = new Pen(Color.FromArgb(39, Ink));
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
                using var ring = new Pen(Checked ? Leaf : Mint, 2);
                g.DrawEllipse(ring, 20.5f, 1.5f, 34, 34);
                if (Checked) Tick(g, 37.5f, 18.5f, color.GetBrightness() < .54f ? Paper : Ink);
            }
        }
        float labelSize = Text.Length > 13 && width < 145 ? 12.5f : 14;
        Label(g, Text, new(0, h - 26, width, 22), Checked ? Pine : Ink, labelSize, Face.Strong, StringAlignment.Center);
        if (focus) Round(g, new(4, 4, width - 8, h - 8), 9, Color.Transparent, Ink, 1.5f);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            portrait?.Dispose();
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
        Label(g, Text, new(0, 0, 177, 40), Enabled ? Ink : Muted, 16);
        g.TranslateTransform(0, 2);
        bool hot = Enabled && Hover(this);
        var track = !Enabled ? Line : Checked ? (hot ? Pine : Leaf) : (hot ? Muted : Color.FromArgb(127, 134, 120));
        Round(g, new(191, 8, 35, 20), 10, track);
        g.FillEllipse(Brushes.White, Checked ? 209 : 194, 11, 14, 14);
        if (Checked) Tick(g, 216, 18, Leaf);
        if (Focused && ShowFocusCues) Round(g, new(188, 5, 40, 26), 13, Color.Transparent, Pine, 1.5f);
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
        AccessibleDescription = $"Use the arrow keys to adjust between {min} and {max}.";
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
            set { if (int.TryParse(value, out var n)) owner.SetValue(n); }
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
        base.OnMouseWheel(e);
        if (Focused) SetValue(Value + Math.Sign(e.Delta));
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
        Prepare(g, ClientSize, 500, 40);
        Label(g, Text, new(0, 0, 102, 40), Enabled ? Ink : Muted, 16);
        Label(g, $"{Value}{unit}", new(441, 0, 59, 40), Enabled ? Pine : Muted, 15, Face.Strong, StringAlignment.Far);
        g.TranslateTransform(0, 2);
        float x = Start + (End - Start) * (float)(Value - min) / (max - min);
        using var bed = new Pen(Line, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var bar = new Pen(Enabled ? Leaf : Line, 5) { StartCap = LineCap.Round };
        g.DrawLine(bed, Start, 18, End, 18);
        g.DrawLine(bar, Start, 18, x, 18);
        if (Enabled && (Hover(this) || Focused))
        {
            using var halo = new SolidBrush(Color.FromArgb(44, Leaf));
            g.FillEllipse(halo, x - 13, 5, 26, 26);
        }
        using var pen = new Pen(Enabled ? Leaf : Line, 3);
        g.FillEllipse(Brushes.White, x - 7, 11, 14, 14);
        g.DrawEllipse(pen, x - 7, 11, 14, 14);
        if (Focused && ShowFocusCues)
        {
            using var ring = new Pen(Ink, 1.5f);
            g.DrawEllipse(ring, x - 12, 6, 24, 24);
        }
    }
}
