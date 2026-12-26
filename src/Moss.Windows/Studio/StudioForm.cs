using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed class StudioForm : Form
{
    private const int CanvasWidth = 880, CanvasHeight = 600, LeftPane = 324;
    private const int X = LeftPane + 28, Content = CanvasWidth - X - 28;
    private readonly List<(Control Control, Rectangle Bounds)> positions = [];
    private readonly List<Action<Preferences>> bindings = [];
    private readonly Action<Preferences> changed;
    private readonly PetScene scene = new();
    private readonly ToolTip hints = new() { ShowAlways = true };
    private readonly Icon icon;
    private Preferences options;

    public StudioForm(Preferences initial, Action<Preferences> changed, Action<Act> play)
    {
        this.changed = changed;
        options = initial;
        Text = "Moss  ·  Companion studio";
        using var stream = typeof(StudioForm).Assembly.GetManifestResourceStream("Moss.ico")!;
        icon = new Icon(stream);
        Icon = icon;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Paper;
        ForeColor = Ink;
        DoubleBuffered = true;
        SuspendLayout();

        AddCompanions();
        AddCoats();
        AddSlider("Size", 48, 160, " px", 341, p => p.Size, n => options with { Size = n });
        AddSlider("Cursor gap", 0, 80, " px", 379, p => p.Gap, n => options with { Gap = n });
        AddSlider("Response", 40, 200, "%", 417, p => p.Speed, n => options with { Speed = n });
        AddSwitch("Outline", 0, 0, p => p.Outline, b => options with { Outline = b });
        AddSwitch("Particles", 0, 1, p => p.Effects, b => options with { Effects = b });
        AddSwitch("Sound", 0, 2, p => p.Sound, b => options with { Sound = b });
        AddSwitch("Reduce motion", 1, 0, p => p.ReducedMotion, b => options with { ReducedMotion = b });
        AddSwitch("Hide in full screen", 1, 1, p => p.HideFullscreen, b => options with { HideFullscreen = b });
        AddSwitch("Fade while typing", 1, 2, p => p.FadeTyping, b => options with { FadeTyping = b });

        Place(this, scene, 0, 0, LeftPane, 363);
        var actions = new ActionPicker(action => scene.Action = action);
        Place(this, actions, 24, 395, 118, 41);
        var send = new StudioButton("Play on desktop") { Primary = true };
        send.Click += (_, _) => play(scene.Action);
        Place(this, send, 151, 395, 149, 41);
        AccessibleDescription = "Click to paw, drag to grab and scroll to roll. " +
            "Wiggle the pointer slowly to purr or quickly to tumble.";

        Sync(initial);
        Fit(Screen.FromPoint(Cursor.Position).WorkingArea);
        ResumeLayout();
    }

    private void AddCompanions()
    {
        var group = new Panel { AccessibleName = "Companion" };
        Place(this, group, X, 61, Content, 171);
        using var renderer = new PetRenderer();
        foreach (var pet in Enum.GetValues<Species>())
        {
            var name = $"{Roster.Name(pet)} · {Roster.Kind(pet)}";
            var tile = new ChoiceTile(Roster.Name(pet), ChoiceTile.Portrait(renderer, pet))
            {
                AccessibleName = name
            };
            hints.SetToolTip(tile, name);
            Place(group, tile, (int)pet % 6 * 85, (int)pet / 6 * 89, 75, 82);
            tile.Click += (_, _) => Apply(options with { Pet = pet });
            bindings.Add(value => tile.Checked = tile.TabStop = value.Pet == pet);
        }
    }

    private void AddCoats()
    {
        var group = new Panel { AccessibleName = "Coat" };
        Place(this, group, X, 265, Content, 57);
        foreach (var coat in Enum.GetValues<Coat>())
        {
            var swatch = new ChoiceTile(coat.ToString(), coat);
            Place(group, swatch, (int)coat * 85, 0, 75, 57);
            swatch.Click += (_, _) => Apply(options with { Coat = coat });
            bindings.Add(value => swatch.Checked = swatch.TabStop = value.Coat == coat);
        }
    }

    private void AddSlider(string name, int min, int max, string unit, int y,
        Func<Preferences, int> read, Func<int, Preferences> write)
    {
        var slider = new StudioSlider(name, min, max, unit, n => Apply(write(n)));
        Place(this, slider, X, y, Content, 36);
        bindings.Add(value => slider.Value = read(value));
    }

    private void AddSwitch(string name, int column, int row,
        Func<Preferences, bool> read, Func<bool, Preferences> write)
    {
        var toggle = new StudioSwitch(name);
        toggle.Click += (_, _) => Apply(write(toggle.Checked));
        Place(this, toggle, X + column * 271, 473 + row * 36, 229, 36);
        bindings.Add(value => toggle.Checked = read(value));
    }

    public void Sync(Preferences value)
    {
        options = value;
        foreach (var update in bindings) update(value);
        scene.Options = value;
    }

    private void Apply(Preferences value)
    {
        if (options == value) return;
        Sync(value);
        changed(value);
    }

    private void Place(Control parent, Control control, int x, int y, int width, int height)
    {
        control.TabIndex = parent.Controls.Count;
        parent.Controls.Add(control);
        positions.Add((control, new Rectangle(x, y, width, height)));
    }

    // Recalculate from design coordinates each time. Avoid accumulating rounding
    // errors when the studio travels between monitors with different DPI.
    private void Fit(Rectangle workspace)
    {
        var chrome = SizeFromClientSize(Size.Empty);
        float scale = Math.Min(DeviceDpi / 96f, Math.Min(
            (workspace.Width - chrome.Width - 12f) / CanvasWidth,
            (workspace.Height - chrome.Height - 12f) / CanvasHeight));
        int P(int v) => (int)MathF.Round(v * scale);
        SuspendLayout();
        ClientSize = new Size(P(CanvasWidth), P(CanvasHeight));
        foreach (var (control, rect) in positions)
            control.SetBounds(P(rect.X), P(rect.Y), P(rect.Width), P(rect.Height));
        ResumeLayout();
        Invalidate(true);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Fit(Screen.FromControl(this).WorkingArea);
        CenterToScreen();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        Fit(Screen.FromRectangle(e.SuggestedRectangle).WorkingArea);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        Close();
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Prepare(g, ClientSize, CanvasWidth, CanvasHeight);
        using var pine = new SolidBrush(Pine);
        g.FillRectangle(pine, 0, 0, LeftPane, CanvasHeight);
        Label(g, "Choose a companion", new(X, 13, 310, 40), Ink, 23, Face.Title);
        Label(g, "Changes apply instantly", new(X + 320, 17, 180, 37), Muted, 13, align: StringAlignment.Far);
        Label(g, "Coat", new(X, 238, 150, 26), Ink, 16, Face.Strong);
        using var rule = new Pen(Line);
        g.DrawLine(rule, X, 332, X + Content, 332);
        g.DrawLine(rule, X, 462, X + Content, 462);

        Label(g, "Preview action", new(24, 362, 260, 25), Paper, 15, Face.Strong);
        using var separator = new Pen(Color.FromArgb(65, Paper));
        g.DrawLine(separator, 24, 457, 300, 457);
        Label(g, "Desktop gestures", new(24, 470, 260, 24), Paper, 15, Face.Strong);
        Gesture(g, 499, "Click / drag", "Paw / grab");
        Gesture(g, 525, "Scroll", "Roll over");
        Gesture(g, 551, "Slow / quick wiggle", "Purr / tumble");
    }

    private static void Gesture(Graphics g, int y, string input, string action)
    {
        Label(g, input, new(24, y, 155, 22), Mint, 13.5f);
        Label(g, action, new(183, y, 117, 22), Paper, 13.5f, align: StringAlignment.Far);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            hints.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
