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
        var sections = new Panel { AccessibleName = "Look categories", AccessibleRole = AccessibleRole.Grouping };
        Place(looks, sections, 0, 0, 338, 36);
        var face = new LookSection("Face and coat", false) { Checked = true };
        var styles = new LookSection("Outfits and home", true);
        Place(sections, face, 0, 0, 169, 36);
        Place(sections, styles, 169, 0, 169, 36);
        var reset = new LookButton("Reset look", 117);
        reset.Click += (_, _) => Apply(styles.Checked ? options with
        {
            Outfit = Outfit.None, Thread = ThreadColor.Pine, Mittens = false, Decor = HomeDecor.Natural
        } : options with
        {
            Coat = Coat.Natural, CoatColor = null, EyeColor = null, EarColor = null, EyeSize = 1, EarSize = 1
        });
        Place(looks, reset, 383, 1, 117, 34);
        var personal = new StudioSwitch("Only this pet")
        {
            AccessibleDescription = "Keep a separate face, coat, outfit and home for this pet. " +
                "Turn off to use the shared look without erasing this pet’s choices."
        };
        personal.Click += (_, _) => Apply(PersonalLooks.SetPersonal(options, personal.Checked));
        hints.SetToolTip(personal, personal.AccessibleDescription);
        Place(looks, personal, 271, 44, 229, 40);

        // Keep the alternative canary summary inside the same row so
        // changing sections cannot reveal both sets of controls.
        var presets = new Panel { AccessibleName = "Coat presets", AccessibleRole = AccessibleRole.Grouping };
        Place(looks, presets, 0, 94, Content, 63);
        var coats = new Panel { AccessibleName = "Coat" };
        Place(presets, coats, 0, 0, Content, 63);
        var canary = new CanaryCoat();
        Place(presets, canary, 0, 0, Content, 63);
        bindings.Add(value =>
        {
            canary.Visible = value.Pet == Species.Finch;
            canary.SetColor(value.CoatColor);
            coats.Visible = coats.Enabled = value.Pet != Species.Finch;
        });
        foreach (var coat in Enum.GetValues<Coat>())
        {
            var swatch = new ChoiceTile(coat.ToString(), coat);
            Place(coats, swatch, (int)coat * 85, 0, 75, 63);
            swatch.Click += (_, _) => Apply(options with { Coat = coat, CoatColor = null });
            bindings.Add(value =>
            {
                swatch.Checked = value.Coat == coat && value.CoatColor == null;
                swatch.TabStop = value.Coat == coat;
            });
        }

        Colors("Coat", 168, ["#302b42", "#8d5647", "#d77e46", "#f5c075", "#eee3d2", "#81ac97", "#9d8fcd"],
            p => p.CoatColor, hex => options with { Coat = Coat.Natural, CoatColor = hex });
        Colors("Eye", 218, ["#291e29", "#96532d", "#eca42d", "#91bc47", "#209e8e", "#469ee0", "#8f63db"],
            p => p.EyeColor, hex => options with { EyeColor = hex });
        Colors("Ear", 268, ["#372e42", "#965944", "#df815a", "#f4ada8", "#e17997", "#b095dc", "#7bb9c8"],
            p => p.EarColor, hex => options with { EarColor = hex });
        SizeControl("Eye size", 354, p => p.EyeSize, size => options with { EyeSize = size });
        SizeControl("Ear size", 407, p => p.EarSize, size => options with { EarSize = size });

        var jelly = new StudioSlider("Softness", 0, 100, "%", n => Apply(options with { Softness = n }));
        Place(looks, jelly, 0, 456, Content, 40);
        hints.SetToolTip(jelly, "Softness applies to all sculpted pets. Choose zero for a solid finish.");
        bindings.Add(value => jelly.Value = value.Softness);

        var details = looks.Controls.Cast<Control>().Where(control =>
            control != sections && control != reset && control != personal).ToArray();
        var wardrobe = AddWardrobe();
        face.Click += (_, _) => SelectSection(false);
        styles.Click += (_, _) => SelectSection(true);
        SelectSection(false);
        bindings.Add(ShowMode);

        void SelectSection(bool dress)
        {
            face.Checked = face.TabStop = !dress;
            styles.Checked = styles.TabStop = dress;
            wardrobe.Visible = dress;
            foreach (var control in details) control.Visible = !dress;
            reset.Text = reset.AccessibleName = dress ? "Reset styles" : "Reset look";
            reset.AccessibleDescription = dress
                ? "Remove clothing and mittens and restore the original thread and home."
                : "Restore the original colors, eyes and ears for this look.";
            hints.SetToolTip(reset, reset.AccessibleDescription);
            ShowMode(options);
        }

        void ShowMode(Preferences value)
        {
            jelly.Visible = !styles.Checked && value.Sculpted;
            personal.Checked = value.SharedLook != null;
            looks.SetMode(styles.Checked, personal.Checked ? Roster.Current(value).Name : null);
        }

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
            if (name == "Ear size") hints.SetToolTip(slider, "Also adjusts tufts, crests and fins on other pets.");
            Place(looks, slider, 0, y, Content, 40);
            bindings.Add(value => slider.Value = (int)MathF.Round(100 * read(value)));
        }
    }
}

internal sealed class LookPage : Panel
{
    private bool wardrobe;
    private string scope = "";

    public LookPage()
    {
        AccessibleName = "Pet appearance";
        AccessibleRole = AccessibleRole.PropertyPage;
        BackColor = Paper;
        DoubleBuffered = true;
    }

    public void SetMode(bool dress, string? name)
    {
        wardrobe = dress;
        scope = name == null ? "Shared look" : $"{name}’s look";
        AccessibleDescription = scope + ". " + (wardrobe ? "Choose clothing, mittens, thread color and home decorations."
            : "Use the first swatch to restore a color.");
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, 500, 509);
        Label(g, scope, new(2, 44, 260, 40), Pine, 17, Face.Strong);
        if (wardrobe) return;
        using var line = new Pen(Line);
        Label(g, "Coat", new(0, 168, 65, 42), Ink, 16);
        Label(g, "Eyes", new(0, 218, 65, 42), Ink, 16);
        Label(g, "Ears", new(0, 268, 65, 42), Ink, 16);
        Label(g, "Shape", new(0, 317, 140, 26), Ink, 17, Face.Strong);
        g.DrawLine(line, 67, 331, 500, 331);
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
            if (Checked && Hex != null && Enabled) Tick(g, 19, 21, OnSwatch(color));
        }
        if (Focused && ShowFocusCues) FocusRing(g, new(1, 1, 36, 40), 8, Pine);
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
        Round(g, new(1, 1, width - 2, 32), 10, !Enabled ? Paper : !hot ? Linen :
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
        if (Focused && ShowFocusCues) FocusRing(g, new(4, 4, width - 8, 26), 7, ink);
    }
}
