using System.ComponentModel;
using System.Drawing.Drawing2D;
using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed partial class StudioForm
{
    private readonly LookPage looks = new();

    private void AddLooks()
    {
        Place(this, looks, X, 84, Content, 509);
        var reset = new LookButton("Reset look", 117);
        reset.Click += (_, _) => Apply(options with
        {
            Coat = Coat.Natural, CoatColor = null, EyeColor = null, EarColor = null, EyeSize = 1, EarSize = 1
        });
        hints.SetToolTip(reset, "Restore the original colors, eyes and ears for all companions.");
        Place(looks, reset, 383, 0, 117, 34);
        var live = new LookButton("Use Live 2D", 120) { BackColor = LookPage.LockBackground };
        live.Click += (_, _) => Apply(options with { Sculpted = false });
        Place(looks, live, 364, 59, 120, 34);
        bindings.Add(value =>
        {
            bool locked = value.Sculpted && !value.Guest;
            reset.Enabled = !locked;
            live.Visible = locked;
            looks.SetMode(locked);
        });

        Colors("Coat", 145, ["#302b42", "#8d5647", "#d77e46", "#f5c075", "#eee3d2", "#81ac97", "#9d8fcd"],
            p => p.CoatColor, hex => options with { Coat = Coat.Natural, CoatColor = hex });
        Colors("Eye", 202, ["#291e29", "#96532d", "#eca42d", "#91bc47", "#209e8e", "#469ee0", "#8f63db"],
            p => p.EyeColor, hex => options with { EyeColor = hex });
        Colors("Ear", 259, ["#372e42", "#965944", "#df815a", "#f4ada8", "#e17997", "#b095dc", "#7bb9c8"],
            p => p.EarColor, hex => options with { EarColor = hex });
        SizeControl("Eye size", 354, p => p.EyeSize, size => options with { EyeSize = size });
        SizeControl("Ear size", 407, p => p.EarSize, size => options with { EarSize = size });

        void Colors(string name, int y, string[] colors, Func<Preferences, string?> read,
            Func<string?, Preferences> write)
        {
            var row = new Panel { AccessibleName = name + " color", AccessibleRole = AccessibleRole.Grouping };
            Place(looks, row, 67, y, 304, 42);
            var picker = new LookButton("Custom", 118, picker: true);
            Place(looks, picker, 382, y + 4, 118, 34);
            hints.SetToolTip(picker, $"Mix a custom {name.ToLowerInvariant()} color");
            picker.Click += (_, _) =>
            {
                using var dialog = new ColorDialog
                {
                    FullOpen = true,
                    Color = ColorTranslator.FromHtml(read(options) ?? colors[0])
                };
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    Apply(write($"#{dialog.Color.ToArgb() & 0xffffff:x6}"));
            };
            for (int i = 0; i <= colors.Length; i++)
            {
                var hex = i == 0 ? null : colors[i - 1];
                var dot = new LookSwatch(name, hex);
                Place(row, dot, i * 38, 0, 38, 42);
                hints.SetToolTip(dot, dot.AccessibleName);
                dot.Click += (_, _) => Apply(write(hex));
            }
            bindings.Add(value =>
            {
                row.Enabled = picker.Enabled = !value.Sculpted || value.Guest;
                string? hex = read(value);
                bool custom = hex != null && !colors.Contains(hex, StringComparer.OrdinalIgnoreCase);
                foreach (var dot in row.Controls.OfType<LookSwatch>())
                {
                    dot.Checked = string.Equals(dot.Hex, hex, StringComparison.OrdinalIgnoreCase);
                    dot.TabStop = dot.Checked || custom && dot.Hex == null;
                }
                picker.Text = hex ?? "Custom";
                picker.AccessibleName = $"Custom {name.ToLowerInvariant()} color" + (hex == null ? "" : $", {hex}");
                picker.Swatch = hex;
            });
        }

        void SizeControl(string name, int y, Func<Preferences, float> read, Func<float, Preferences> write)
        {
            var slider = new StudioSlider(name, 75, 125, "%", n => Apply(write(n / 100f)));
            Place(looks, slider, 0, y, Content, 40);
            bindings.Add(value =>
            {
                slider.Enabled = !value.Sculpted || value.Guest;
                slider.Value = (int)MathF.Round(100 * read(value));
            });
        }
    }
}

internal sealed class LookPage : Panel
{
    public static readonly Color LockBackground = Color.FromArgb(253, 237, 207);
    private bool locked;

    public LookPage()
    {
        AccessibleName = "Pet appearance";
        AccessibleRole = AccessibleRole.PropertyPage;
        BackColor = Paper;
        DoubleBuffered = true;
    }

    public void SetMode(bool sculpted)
    {
        locked = sculpted;
        AccessibleDescription = locked
            ? "Sculpted 3D uses coat presets only. Switch to Live 2D to customize."
            : "Changes apply to all Live 2D companions. Use the first swatch to restore a color.";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 500, 509);
        Label(g, "Pet appearance", new(0, 0, 350, 34), Ink, 23, Face.Title);
        Round(g, new(1, 46, 498, 60), 12, locked ? LockBackground : Color.FromArgb(232, 241, 212));
        Label(g, locked ? "Sculpted 3D uses coat presets only" : "One look for all Live 2D companions",
            new(16, 52, 345, 23), Pine, 16, Face.Strong);
        Label(g, locked ? "Switch to Live 2D to customize your pet." : "Changes appear in the meadow and on your desktop.",
            new(16, 75, 460, 23), Ink, 14);
        using var line = new Pen(Line);
        Label(g, "Colors", new(0, 115, 68, 26), Ink, 17, Face.Strong);
        g.DrawLine(line, 66, 129, 500, 129);
        Label(g, "Coat", new(0, 145, 65, 42), locked ? Muted : Ink, 16);
        Label(g, "Eyes", new(0, 202, 65, 42), locked ? Muted : Ink, 16);
        Label(g, "Ears", new(0, 259, 65, 42), locked ? Muted : Ink, 16);
        Label(g, "Proportions", new(0, 317, 140, 26), Ink, 17, Face.Strong);
        g.DrawLine(line, 111, 331, 500, 331);
        Label(g, "Ear settings also adjust tufts, crests and fins on other pets.",
            new(0, 464, 500, 26), Muted, 14);
    }
}

internal sealed class LookSwatch : StudioChoice
{
    internal string? Hex { get; }

    public LookSwatch(string name, string? hex) : base(hex ?? "Default")
    {
        Hex = hex;
        AccessibleName = $"{name} · {hex ?? "Default color"}";
        AccessibleDescription = "Use the arrow keys to choose a color.";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 38, 42);
        Color color = Hex == null ? Paper : ColorTranslator.FromHtml(Hex);
        using var brush = new SolidBrush(Enabled ? color : Color.FromArgb(75, color));
        using var edge = new Pen(Color.FromArgb(48, Ink));
        g.FillEllipse(brush, 5, 7, 28, 28);
        g.DrawEllipse(edge, 5, 7, 28, 28);
        if (Hex == null)
        {
            using var undo = new Pen(Enabled ? Pine : Muted, 2) { EndCap = LineCap.Round };
            g.DrawArc(undo, 12, 14, 14, 14, 205, 290);
            g.DrawLines(undo, new PointF[] { new(12, 13), new(12, 19), new(18, 19) });
        }
        if (Checked || Enabled && Hover(this))
        {
            using var ring = new Pen(!Enabled ? Line : Checked ? Leaf : Mint, 2);
            g.DrawEllipse(ring, 2, 4, 34, 34);
            if (Checked && Hex != null && Enabled) Tick(g, 19, 21, color.GetBrightness() < .54f ? Paper : Ink);
        }
        if (Focused && ShowFocusCues) Round(g, new(1, 1, 36, 40), 8, Color.Transparent, Pine, 1.5f);
    }
}

internal sealed class LookButton : Button
{
    private readonly int width;
    private readonly bool picker;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Swatch { get; set; }

    public LookButton(string name, int width, bool picker = false)
    {
        this.width = width;
        this.picker = picker;
        BackColor = Paper;
        Text = AccessibleName = name;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        Prepare(g, ClientSize, width, 34);
        bool hot = Enabled && Hover(this);
        var ink = !Enabled ? Muted : !picker && hot ? Paper : Pine;
        Round(g, new(1, 1, width - 2, 32), 10, !Enabled ? Paper : !hot ? Color.FromArgb(245, 242, 227) :
            picker ? Mint : Pine, hot ? Leaf : Line);
        if (picker)
        {
            using var pen = new Pen(ink, 1.5f);
            if (Swatch == null)
            {
                g.DrawLine(pen, 12, 17, 24, 17);
                g.DrawLine(pen, 18, 11, 18, 23);
            }
            else
            {
                using var brush = new SolidBrush(Enabled ? ColorTranslator.FromHtml(Swatch) : Line);
                g.FillEllipse(brush, 10, 9, 16, 16);
                g.DrawEllipse(pen, 10, 9, 16, 16);
            }
        }
        int left = picker ? 25 : 0;
        Label(g, Text, new(left, 0, width - left, 34), ink, 14.5f, Face.Strong, StringAlignment.Center);
        if (Focused && ShowFocusCues) Round(g, new(4, 4, width - 8, 26), 7, Color.Transparent, ink, 1.5f);
    }
}
