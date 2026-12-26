using Moss.Core;
using static Moss.Windows.StudioArt;

namespace Moss.Windows;

internal sealed partial class StudioForm : Form
{
    private const int CanvasWidth = 880, CanvasHeight = 600, LeftPane = 324;
    private const int X = LeftPane + 28, Content = CanvasWidth - X - 28;
    private readonly List<(Control Control, Rectangle Bounds)> positions = [];
    private readonly List<Action<Preferences>> bindings = [];
    private readonly Action<Preferences> changed;
    private readonly StudioTab[] tabs = [
        new("Companions", 151), new("Play", 90), new("Settings", 117), new("Looks", 118)
    ];
    private readonly StudioPage[] pages = [
        new("Choose a pet", "Style", subtitleRight: 290),
        new("Desktop adventures", "Playing minimizes the studio"),
        new("Desktop settings", "Changes apply instantly")
    ];
    private readonly PetScene scene = new();
    private readonly ToolTip hints = new() { ShowAlways = true };
    private readonly Icon icon;
    private Preferences options;
    private int currentTab;

    public StudioForm(Preferences initial, Action<Preferences> changed, Action<Act> play, Action<Activity> activity,
        Action<Act>? previewSound = null, Action? rub = null)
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

        var star = new StudioLink("Star on GitHub", "https://github.com/aryan-astra/Moss");
        var donate = new StudioLink("Donate", "https://buymeacoffee.com/ryanlovescaffeine", donate: true);
        hints.SetToolTip(star, "Open Moss on GitHub");
        hints.SetToolTip(donate, "Support Moss on Buy Me a Coffee");

        var bar = new Panel { AccessibleName = "Studio sections", AccessibleRole = AccessibleRole.PageTabList };
        Place(this, bar, X, 41, Content, 36);
        int x = 0;
        foreach (var tab in tabs)
        {
            int index = Array.IndexOf(tabs, tab);
            Place(bar, tab, x, 0, tab.DesignWidth, 36);
            x += tab.DesignWidth + 8;
            tab.AccessibleDescription = $"Ctrl+{index + 1}";
            hints.SetToolTip(tab, $"{tab.Text}    Ctrl+{index + 1}");
            tab.Click += (_, _) => SelectPage(index);
        }
        foreach (var page in pages) Place(this, page, X, 84, Content, 509);
        AddCompanions(pages[0]);
        AddActivities(pages[1], activity);
        AddSettings(pages[2]);
        AddLooks();
        SelectPage(0);

        Place(this, scene, 0, 0, LeftPane, 363);
        scene.Gesture += Sound;
        scene.Rub += () => { if (options.Sound) rub?.Invoke(); };
        var headphones = new HeadphonePreview();
        headphones.CheckedChanged += (_, _) => scene.Headphones = headphones.Checked;
        hints.SetToolTip(headphones, headphones.AccessibleDescription);
        Place(this, headphones, 161, 363, 139, 28);
        var actions = new ActionPicker(action =>
        {
            scene.Action = action;
            Sound(action);
        });
        Place(this, actions, 24, 395, 118, 41);
        var send = new StudioButton("Play on desktop") { Primary = true };
        send.Click += (_, _) => play(scene.Action);
        Place(this, send, 151, 395, 149, 41);
        AddGesture(Act.Pat, "Click or rub the head", 491);
        AddGesture(Act.Dizzy, "Wiggle fast on the head", 526);
        AccessibleDescription = "Click to paw, drag to grab and scroll to roll. " +
            "Wiggle the pointer slowly to purr or quickly to tumble.";
        hints.SetToolTip(actions, AccessibleDescription);
        // Keep keyboard focus on the currently selected tab when opening.
        Place(this, star, X + 248, 5, 145, 30);
        Place(this, donate, X + 401, 5, 99, 30);

        Sync(initial);
        Fit(Screen.FromPoint(Cursor.Position).WorkingArea);
        ResumeLayout();

        void Sound(Act action)
        {
            if (options.Sound) previewSound?.Invoke(action);
        }

        void AddGesture(Act action, string instruction, int y)
        {
            var button = new GestureButton(action, instruction);
            button.Click += (_, _) => actions.SelectAction(action);
            hints.SetToolTip(button, $"Preview {action}, or try it on the pet in the meadow or on your desktop.");
            Place(this, button, 24, y, 276, 32);
        }
    }

    private void SelectPage(int index)
    {
        currentTab = index;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].Checked = tabs[i].TabStop = i == index;
        }
        for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
        looks.Visible = index == 3;
    }

    private void AddCompanions(StudioPage page)
    {
        var styles = new Panel { AccessibleName = "Companion style", AccessibleRole = AccessibleRole.Grouping };
        Place(page, styles, 300, 0, 200, 36);
        foreach (bool anime in new[] { false, true })
        {
            var choice = new StyleChoice(anime);
            Place(styles, choice, anime ? 100 : 0, 0, 100, 36);
            choice.Click += (_, _) => Apply(options with { Anime = anime });
            bindings.Add(value => choice.Checked = choice.TabStop = value.Anime == anime);
        }

        var filters = new Panel { AccessibleName = "Companion groups", AccessibleRole = AccessibleRole.Grouping };
        Place(page, filters, 0, 43, Content, 32);
        var grids = new List<(GroupChoice Filter, Panel Grid)>();
        var portraits = new List<(Companion Pet, ChoiceTile Tile)>();
        var portraitStyle = options;
        using var renderer = new PetRenderer();
        foreach (var group in Roster.Groups)
        {
            var filter = new GroupChoice(group.Key, group.Count());
            Place(filters, filter, grids.Count * 101, 0, 94, 32);
            filter.Click += (_, _) => Browse(group.Key);
            var grid = new Panel { AccessibleName = group.Key + " companions", AccessibleRole = AccessibleRole.Grouping };
            Place(page, grid, 0, 85, Content, 309);
            grids.Add((filter, grid));
            int columns = group.Count() is <= 6 or 9 ? 3 : 4;
            int rows = Math.Max(2, (group.Count() + columns - 1) / columns);
            int width = (Content + 7) / columns - 7, height = (309 + 6) / rows - 6;
            foreach (var pet in group)
            {
                var name = $"{pet.Name} · {pet.Kind} · {pet.Trait}";
                var tile = new ChoiceTile(pet.Name, ChoiceTile.Portrait(renderer, pet.Select(options)),
                    columns, width, height) { AccessibleName = name };
                int index = grid.Controls.Count;
                portraits.Add((pet, tile));
                hints.SetToolTip(tile, $"{name}\n{Roster.Home(pet.Pet)}");
                Place(grid, tile, index % columns * (width + 7), index / columns * (height + 6), width, height);
                tile.Click += (_, _) => Apply(pet.Select(options));
                bindings.Add(value =>
                {
                    tile.Checked = pet.Matches(value);
                    tile.TabStop = tile.Checked || index == 0 && Roster.Current(value).Group != group.Key;
                });
            }
        }
        var selected = Roster.Current(options);
        Browse(selected.Group);
        bindings.Add(value =>
        {
            if (!selected.Matches(value))
            {
                selected = Roster.Current(value);
                Browse(selected.Group);
            }
            if (portraitStyle.Anime == value.Anime && portraitStyle.Sculpted == value.Sculpted) return;
            using var art = new PetRenderer();
            foreach (var (pet, tile) in portraits)
                tile.SwitchPortrait(art, pet, portraitStyle, value);
            portraitStyle = value;
        });

        // Browsing a group must never change the pet on the desktop.
        void Browse(CompanionGroup group)
        {
            foreach (var (filter, grid) in grids)
                grid.Visible = filter.Checked = filter.TabStop = filter.Text == group.ToString();
        }

        page.Section("Coat", 405, () => options.Sculpted && !options.Guest ? "Presets" :
            options.CoatColor is { } color ? $"Custom {color}  ·  Edit in Looks" : "More colors in Looks");
        var coats = new Panel { AccessibleName = "Coat" };
        Place(page, coats, 0, 438, Content, 63);
        var canary = new CanaryCoat();
        Place(page, canary, 0, 438, Content, 63);
        bindings.Add(value =>
        {
            canary.Visible = value.Pet == Species.Finch;
            canary.SetColor(value.Sculpted && !value.Guest ? null : value.CoatColor);
            coats.Visible = coats.Enabled = value.Pet != Species.Finch;
        });
        foreach (var coat in Enum.GetValues<Coat>())
        {
            var swatch = new ChoiceTile(coat.ToString(), coat);
            Place(coats, swatch, (int)coat * 85, 0, 75, 63);
            swatch.Click += (_, _) => Apply(options with { Coat = coat, CoatColor = null });
            bindings.Add(value =>
            {
                swatch.Checked = value.Coat == coat && (value.CoatColor == null || value.Sculpted && !value.Guest);
                swatch.TabStop = value.Coat == coat;
            });
        }
    }

    private void AddActivities(StudioPage page, Action<Activity> trigger)
    {
        Row(46, 78, Activity.Follow, Activity.Roam, Activity.Perch);
        page.Section("Toys", 137, () => "Click, hold or drag on the desktop");
        Row(168, 80, Activity.Yarn, Activity.Football, Activity.Bubble, Activity.Butterfly);
        page.Section("Visit a corner", 261);
        Row(292, 50, Activity.TopLeft, Activity.TopRight, Activity.BottomLeft, Activity.BottomRight);
        page.Section("Home", 355, () => Roster.Home(options.Pet));
        Row(386, 78, Activity.Build, Activity.Home, Activity.ClearHouse);
        page.Note("Ctrl+Alt+Shift+M pauses or resumes Moss when available.", 477);

        void Row(int y, int h, params Activity[] activities)
        {
            int stride = activities.Length == 3 ? 170 : 127;
            int width = Content - stride * (activities.Length - 1);
            for (int i = 0; i < activities.Length; i++)
            {
                var kind = activities[i];
                string title = kind is Activity.Yarn or Activity.Football or Activity.Bubble or Activity.Butterfly
                    ? kind.ToString() : Roster.Label(kind);
                var button = new ActivityButton(kind, title, width, h);
                hints.SetToolTip(button, kind switch
                {
                    Activity.Yarn or Activity.Football => "Click to tap. Drag and release to toss.",
                    Activity.Bubble => "Click the bubble or brush it with the pointer to pop it.",
                    Activity.Butterfly => "Hold to catch the butterfly. Release to let it fly.",
                    _ => Roster.Label(kind)
                });
                button.Click += (_, _) => trigger(kind);
                Place(page, button, i * stride, y, width, h);
            }
        }
    }

    private void AddSettings(StudioPage page)
    {
        AddSlider("Size", 36, 160, " px", 44, p => p.Size, n => options with { Size = n });
        AddSlider("Cursor gap", 0, 80, " px", 87, p => p.Gap, n => options with { Gap = n });
        AddSlider("Response", 40, 200, "%", 130, p => p.Speed, n => options with { Speed = n });
        AddSlider("Tempo", 50, 150, "%", 173, p => p.Tempo, n => options with { Tempo = n });
        AddSlider("Volume", 0, 100, "%", 216, p => p.Volume, n => options with { Volume = n });
        page.Section("Behavior", 270);
        AddSwitch("Outline", 0, 0, p => p.Outline, b => options with { Outline = b });
        AddSwitch("Particles", 0, 1, p => p.Effects, b => options with { Effects = b });
        AddSwitch("Sound", 0, 2, p => p.Sound, b => options with { Sound = b });
        AddSwitch("Idle adventures", 1, 0, p => p.Explore, b => options with { Explore = b });
        AddSwitch("Reduce motion", 1, 1, p => p.ReducedMotion, b => options with { ReducedMotion = b });
        AddSwitch("Hide in full screen", 1, 2, p => p.HideFullscreen, b => options with { HideFullscreen = b });
        page.Section("Extras", 431, () => options.Guest ? "This pet uses Live 2D" : "Optional desktop effects");
        var media = new StudioSwitch("Headphones");
        media.AccessibleDescription = "Show headphones during playback. Hover over them for media controls.";
        hints.SetToolTip(media, media.AccessibleDescription);
        media.Click += (_, _) => Apply(options with { Media = media.Checked });
        bindings.Add(value => media.Checked = value.Media);
        Place(page, media, 0, 463, 229, 40);
        var sculpted = new StudioSwitch("Sculpted 3D");
        sculpted.AccessibleDescription = "Switch from Live 2D to Sculpted 3D for one of the 16 original residents.";
        hints.SetToolTip(sculpted, sculpted.AccessibleDescription);
        sculpted.Click += (_, _) => Apply(options with { Sculpted = sculpted.Checked });
        bindings.Add(value =>
        {
            sculpted.Enabled = !value.Guest;
            sculpted.Checked = value.Sculpted && !value.Guest;
        });
        Place(page, sculpted, 271, 463, 229, 40);
    }

    private void AddSlider(string name, int min, int max, string unit, int y,
        Func<Preferences, int> read, Func<int, Preferences> write)
    {
        var slider = new StudioSlider(name, min, max, unit, n => Apply(write(n)));
        Place(pages[2], slider, 0, y, Content, 40);
        bindings.Add(value => slider.Value = read(value));
    }

    private void AddSwitch(string name, int column, int row,
        Func<Preferences, bool> read, Func<bool, Preferences> write)
    {
        var toggle = new StudioSwitch(name);
        toggle.Click += (_, _) => Apply(write(toggle.Checked));
        Place(pages[2], toggle, column * 271, 299 + row * 42, 229, 40);
        bindings.Add(value => toggle.Checked = read(value));
    }

    public void Sync(Preferences value)
    {
        options = value;
        foreach (var update in bindings) update(value);
        foreach (var page in pages) page.Invalidate();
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
        // Scale edges instead of rounding the origin and size separately. At
        // fractional DPI that sum can put the last row a pixel outside its panel.
        foreach (var (control, rect) in positions)
        {
            var parent = control.Parent!.ClientSize;
            control.Bounds = Rectangle.FromLTRB(P(rect.Left), P(rect.Top),
                Math.Min(parent.Width, P(rect.Right)), Math.Min(parent.Height, P(rect.Bottom)));
        }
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
        bool inTabs = tabs[currentTab].Focused;
        int next = keyData switch
        {
            Keys.Control | Keys.D1 => 0,
            Keys.Control | Keys.D2 => 1,
            Keys.Control | Keys.D3 => 2,
            Keys.Control | Keys.D4 => 3,
            Keys.Control | Keys.Tab => (currentTab + 1) % tabs.Length,
            Keys.Control | Keys.Shift | Keys.Tab => (currentTab + tabs.Length - 1) % tabs.Length,
            Keys.Right when inTabs => (currentTab + 1) % tabs.Length,
            Keys.Left when inTabs => (currentTab + tabs.Length - 1) % tabs.Length,
            _ => -1
        };
        if (next >= 0)
        {
            SelectPage(next);
            tabs[next].Focus();
            return true;
        }
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        Close();
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(Paper);
        Prepare(g, ClientSize, CanvasWidth, CanvasHeight);
        using var pine = new SolidBrush(Pine);
        g.FillRectangle(pine, 0, 0, LeftPane, CanvasHeight);
        Label(g, "Moss", new(X, 3, 110, 32), Pine, 22, Face.Title);
        using var leaf = new SolidBrush(Leaf);
        using var sprout = new System.Drawing.Drawing2D.GraphicsPath();
        sprout.AddBezier(X + 66, 23, X + 65, 12, X + 75, 14, X + 80, 9);
        sprout.AddBezier(X + 80, 9, X + 81, 20, X + 73, 25, X + 66, 23);
        g.FillPath(leaf, sprout);
        using var stem = new Pen(Leaf, 1.5f);
        g.DrawLine(stem, X + 63, 26, X + 70, 20);
        Label(g, "Preview action", new(24, 362, 260, 25), Paper, 15, Face.Strong);
        using var separator = new Pen(Color.FromArgb(65, Paper));
        g.DrawLine(separator, 24, 457, 300, 457);
        Label(g, "Try a gesture", new(24, 466, 260, 24), Paper, 16, Face.Strong);
        Label(g, "Ctrl + Tab", new(24, 566, 155, 22), Mint, 14.5f);
        Label(g, "Switch tabs", new(183, 566, 117, 22), Paper, 14.5f, align: StringAlignment.Far);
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
