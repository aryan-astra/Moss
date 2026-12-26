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
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = align,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };
        g.DrawString(text, font, fill, rect, format);
    }

    public static void Round(Graphics g, RectangleF box, float radius, Color fill,
        Color edge = default, float weight = 1)
    {
        using var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(box.Left, box.Top, d, d, 180, 90);
        path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
        path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
        path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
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

    public static bool Hover(Control c) => c.ClientRectangle.Contains(c.PointToClient(Cursor.Position));
}

internal sealed class ChoiceTile : RadioButton
{
    private readonly Bitmap? portrait;
    private readonly Coat coat;

    public ChoiceTile(string name, Bitmap portrait) : this(name, Coat.Natural) => this.portrait = portrait;

    public ChoiceTile(string name, Coat coat)
    {
        this.coat = coat;
        AutoSize = false;
        Cursor = Cursors.Hand;
        Text = AccessibleName = name;
        DoubleBuffered = true;
    }

    public static Bitmap Portrait(PetRenderer renderer, Species pet)
    {
        const float scale = .65f;
        var frame = renderer.Render(new Preferences { Pet = pet, Effects = false, Outline = false },
            Choreography.Preview(Act.Idle, .35f, .44f), scale);
        // Copy the silhouette before the renderer reuses its frame for the next pet.
        var bounds = renderer.Bounds;
        var crop = Rectangle.Ceiling(new RectangleF(bounds.X * scale, bounds.Y * scale,
            bounds.Width * scale, bounds.Height * scale));
        crop.Inflate(2, 2);
        crop.Intersect(new Rectangle(Point.Empty, frame.Size));
        return frame.Clone(crop, frame.PixelFormat);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        int step = keyData switch
        {
            Keys.Left => -1,
            Keys.Right => 1,
            Keys.Up => portrait == null ? -1 : -6,
            Keys.Down => portrait == null ? 1 : 6,
            _ => 0
        };
        if (step == 0 || Parent == null) return base.ProcessCmdKey(ref msg, keyData);
        var tiles = Parent.Controls;
        var next = (ChoiceTile)tiles[(TabIndex + step + tiles.Count) % tiles.Count];
        next.Focus();
        if (!next.Checked) next.PerformClick();
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        // ButtonBase may skip background painting when it owns the buffer.
        // Clear it before drawing the rounded card or transparent swatch.
        g.Clear(Paper);
        bool focus = Focused && ShowFocusCues;
        bool hot = Hover(this);
        int h = portrait == null ? 57 : 82;
        Prepare(g, ClientSize, 75, h);
        if (portrait != null)
        {
            Round(g, new(1.5f, 1.5f, 72, 79), 12,
                Checked ? Color.FromArgb(230, 239, 204) : hot ? Color.FromArgb(241, 240, 219) : Color.FromArgb(248, 244, 232),
                Checked ? Leaf : hot ? Mint : Line, Checked ? 2 : 1);
            float fit = Math.Min(58f / portrait.Width, 49f / portrait.Height);
            var w = fit * portrait.Width;
            var height = fit * portrait.Height;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(portrait, (75 - w) / 2, 31 - height / 2, w, height);
            if (Checked)
            {
                using var brush = new SolidBrush(Leaf);
                g.FillEllipse(brush, 55, 5, 15, 15);
                Tick(g, 62.5f, 12.5f, Paper);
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
        Label(g, Text, new(0, h - 23, 75, 19), Checked ? Pine : Ink,
            13, Checked || portrait != null ? Face.Strong : Face.Body, StringAlignment.Center);
        if (focus) Round(g, new(4, 4, 67, h - 8), 9, Color.Transparent, Ink, 1.5f);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) portrait?.Dispose();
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
        Prepare(g, ClientSize, 229, 36);
        Label(g, Text, new(0, 0, 177, 36), Ink, 14.5f);
        bool hot = Hover(this);
        var track = Checked ? (hot ? Pine : Leaf) : (hot ? Muted : Color.FromArgb(146, 150, 136));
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
        Prepare(g, ClientSize, 500, 36);
        Label(g, Text, new(0, 0, 102, 36), Ink, 14.5f);
        Label(g, $"{Value}{unit}", new(441, 0, 59, 36), Pine, 14, Face.Strong, StringAlignment.Far);
        float x = Start + (End - Start) * (float)(Value - min) / (max - min);
        using var bed = new Pen(Line, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var bar = new Pen(Leaf, 5) { StartCap = LineCap.Round };
        g.DrawLine(bed, Start, 18, End, 18);
        g.DrawLine(bar, Start, 18, x, 18);
        if (Hover(this) || Focused)
        {
            using var halo = new SolidBrush(Color.FromArgb(44, Leaf));
            g.FillEllipse(halo, x - 13, 5, 26, 26);
        }
        using var pen = new Pen(Leaf, 3);
        g.FillEllipse(Brushes.White, x - 7, 11, 14, 14);
        g.DrawEllipse(pen, x - 7, 11, 14, 14);
        if (Focused && ShowFocusCues)
        {
            using var ring = new Pen(Ink, 1.5f);
            g.DrawEllipse(ring, x - 12, 6, 24, 24);
        }
    }
}
