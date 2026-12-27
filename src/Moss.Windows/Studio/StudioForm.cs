using System.Drawing.Drawing2D;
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
        new("Desktop play", "Playing minimizes the studio"),
        new("Desktop settings", "Changes apply instantly")
    ];
    private readonly PetScene scene = new();
    private PetRenderer? galleryRenderer;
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
        var send = new StudioButton("Play on desktop") { Primary = true };
        var actions = new ActionPicker(action =>
        {
            send.Enabled = action.HasValue;
            send.Text = send.AccessibleName = action.HasValue ? "Play on desktop" : "Preview only";
            if (action is Act selected)
            {
                scene.Action = selected;
                Sound(selected);
            }
            else scene.PreviewWork();
        });
        Place(this, actions, 24, 395, 118, 41);
        send.Click += (_, _) => { if (!scene.WorkPreview) play(scene.Action); };
        Place(this, send, 151, 395, 149, 41);
        AddGesture(Act.Pat, "Click or rub the head", 491);
        AddGesture(Act.Dizzy, "Wiggle over the head", 526);
        AccessibleDescription = "Choose your companion and try an action in the meadow. " +
            "Press Ctrl+Tab to switch pages or Escape to close the studio.";
        hints.SetToolTip(actions, actions.AccessibleDescription);
        hints.SetToolTip(send, "Play the selected action on your desktop.");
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
        var grids = new List<(CompanionGroup Group, GroupChoice Filter, Panel Grid)>();
        foreach (var group in Roster.Groups)
        {
            var filter = new GroupChoice(group.Key, group.Count());
            Place(filters, filter, grids.Count * 101, 0, 94, 32);
            filter.Click += (_, _) => Browse(group.Key);
            var grid = new Panel { AccessibleName = group.Key + " companions", AccessibleRole = AccessibleRole.Grouping };
            Place(page, grid, 0, 85, Content, 309);
            grids.Add((group.Key, filter, grid));
            int columns = group.Count() is <= 6 or 9 ? 3 : 4;
            int rows = Math.Max(2, (group.Count() + columns - 1) / columns);
            int width = (Content + 7) / columns - 7, height = (309 + 6) / rows - 6;
            foreach (var pet in group)
            {
                var name = $"{pet.Name} · {pet.Kind} · {pet.Trait}";
                // The first paint of each style requests a crop. Unvisited
                // groups share the gallery renderer without pre-rendering.
                var tile = new ChoiceTile(pet,
                    () => ChoiceTile.Portrait(galleryRenderer ??= new PetRenderer(), pet.Select(options)),
                    columns, width, height) { AccessibleName = name };
                int index = grid.Controls.Count;
                hints.SetToolTip(tile, $"{name}\n{Roster.Home(pet.Pet)}");
                Place(grid, tile, index % columns * (width + 7), index / columns * (height + 6), width, height);
                tile.Click += (_, _) => Apply(PersonalLooks.Select(options, pet));
                bindings.Add(value =>
                {
                    tile.SetStyle(value);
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
        });

        // Browsing a group must never change the pet on the desktop.
        void Browse(CompanionGroup group)
        {
            foreach (var (key, filter, grid) in grids)
                grid.Visible = filter.Checked = filter.TabStop = key == group;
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
        Row(44, 76, Activity.Follow, Activity.Roam, Activity.Perch);
        page.Section("Toys", 132);
        Row(164, 96, Activity.Yarn, Activity.Football, Activity.Bubble, Activity.Butterfly, Activity.VillainBall);
        page.Section("Visit a corner", 272);
        Row(304, 44, Activity.TopLeft, Activity.TopRight, Activity.BottomLeft, Activity.BottomRight);
        page.Section("Home", 360, () => Roster.Home(options.Pet));
        Row(392, 76, Activity.Build, Activity.Home, Activity.ClearHouse);
        page.Note("Ctrl+Alt+Shift+M pauses or resumes Moss when available.", 480);

        void Row(int y, int h, params Activity[] activities)
        {
            const int gap = 8;
            int Edge(int i) => (Content + gap) * i / activities.Length;
            for (int i = 0; i < activities.Length; i++)
            {
                var kind = activities[i];
                int x = Edge(i), width = Edge(i + 1) - gap - x;
                string title = kind switch
                {
                    Activity.Yarn or Activity.Football or Activity.Bubble or Activity.Butterfly => kind.ToString(),
                    Activity.VillainBall => "Villain ball",
                    _ => Roster.Label(kind)
                };
                var button = new ActivityButton(kind, title, width, h);
                hints.SetToolTip(button, kind switch
                {
                    Activity.Yarn or Activity.Football => "Click to tap. Drag and release to toss.",
                    Activity.Bubble => "Click the bubble or brush it with the pointer to pop it.",
                    Activity.Butterfly => "Hold to catch the butterfly. Release to let it fly.",
                    Activity.VillainBall => "Tap or toss the ball. Watch it dodge twice before your pet pins it.",
                    _ => Roster.Label(kind)
                });
                button.Click += (_, _) => trigger(kind);
                Place(page, button, x, y, width, h);
            }
        }
    }

    private void AddSettings(StudioPage page)
    {
        AddSlider("Size", 36, 160, " px", 36, p => p.Size, n => options with { Size = n });
        AddSlider("Cursor gap", 0, 80, " px", 76, p => p.Gap, n => options with { Gap = n });
        AddSlider("Response", 40, 200, "%", 116, p => p.Speed, n => options with { Speed = n });
        AddSlider("Tempo", 50, 150, "%", 156, p => p.Tempo, n => options with { Tempo = n });
        AddSlider("Volume", 0, 100, "%", 196, p => p.Volume, n => options with { Volume = n });

        page.Section("Behavior", 240);
        AddSwitch("Idle adventures", 0, 268, p => p.Explore, b => options with { Explore = b },
            "Let your companion explore when the pointer is still.");
        AddSwitch("Sound", 1, 268, p => p.Sound, b => options with { Sound = b });
        AddSwitch("Reactions", 0, 308, p => p.Reactions, b => options with { Reactions = b },
            "React to a busy pointer, high CPU or memory use, and waking from a nap. Reduce motion pauses these reactions.");
        AddSwitch("Reduce motion", 1, 308, p => p.ReducedMotion, b => options with { ReducedMotion = b });
        AddSwitch("Work along", 0, 348, p => p.WorkAlong, b => options with { WorkAlong = b },
            "Your companion types along in supported editors. Moss checks editing activity locally without reading text and skips password fields.");
        AddSwitch("Hide in full screen", 1, 348, p => p.HideFullscreen, b => options with { HideFullscreen = b });

        page.Section("Appearance", 392, () => options.Guest ? "This pet uses Live 2D" : "");
        AddSwitch("Outline", 0, 420, p => p.Outline, b => options with { Outline = b });
        AddSwitch("Particles", 1, 420, p => p.Effects, b => options with { Effects = b });
        AddSwitch("Headphones", 0, 460, p => p.Media, b => options with { Media = b },
            "Show headphones during playback. Click them to open media controls.");
        var sculpted = new StudioSwitch("Sculpted 3D");
        sculpted.AccessibleDescription = "Switch from Live 2D to Sculpted 3D for one of the 16 original residents.";
        hints.SetToolTip(sculpted, sculpted.AccessibleDescription);
        sculpted.Click += (_, _) => Apply(options with { Sculpted = sculpted.Checked });
        bindings.Add(value =>
        {
            sculpted.Enabled = !value.Guest;
            sculpted.Checked = value.Sculpted && !value.Guest;
        });
        Place(page, sculpted, 271, 460, 229, 40);
    }

    private void AddSlider(string name, int min, int max, string unit, int y,
        Func<Preferences, int> read, Func<int, Preferences> write)
    {
        var slider = new StudioSlider(name, min, max, unit, n => Apply(write(n)));
        Place(pages[2], slider, 0, y, Content, 40);
        bindings.Add(value => slider.Value = read(value));
    }

    private void AddSwitch(string name, int column, int y,
        Func<Preferences, bool> read, Func<bool, Preferences> write, string? help = null)
    {
        var toggle = new StudioSwitch(name) { AccessibleDescription = help };
        if (help != null) hints.SetToolTip(toggle, help);
        toggle.Click += (_, _) => Apply(write(toggle.Checked));
        Place(pages[2], toggle, column * 271, y, 229, 40);
        bindings.Add(value => toggle.Checked = read(value));
    }

    public void Sync(Preferences value)
    {
        value = PersonalLooks.Update(options, value);
        options = value;
        foreach (var update in bindings) update(value);
        foreach (var page in pages) page.Invalidate();
        scene.Options = value;
    }

    private void Apply(Preferences value)
    {
        if (options == value) return;
        Sync(value);
        changed(options);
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
            Keys.Home when inTabs => 0,
            Keys.End when inTabs => tabs.Length - 1,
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
        using var linen = new SolidBrush(Linen);
        g.FillRectangle(linen, 0, 0, LeftPane, CanvasHeight);
        using var rule = new Pen(Line);
        g.DrawLine(rule, LeftPane, 0, LeftPane, CanvasHeight);
        DrawBrand(g);
        Label(g, "Preview action", new(24, 363, 132, 28), Pine, 16, Face.Strong);
        g.DrawLine(rule, 24, 452, 300, 452);
        Label(g, "Try a gesture", new(24, 461, 260, 26), Pine, 16, Face.Strong);
        Key("Ctrl", 24);
        Label(g, "+", new(63, 566, 18, 22), Muted, 14, Face.Strong, StringAlignment.Center);
        Key("Tab", 82);
        Label(g, "Switch tabs", new(128, 566, 172, 22), Muted, 14);

        void Key(string key, int x)
        {
            Round(g, new(x, 566, 38, 23), 6, Paper, Line);
            Label(g, key, new(x, 565, 38, 23), Pine, 13, Face.Strong, StringAlignment.Center);
        }
    }

    private static void DrawBrand(Graphics g)
    {
        var state = g.Save();
        g.TranslateTransform(X, 3);
        Label(g, "Moss", new(35, 0, 105, 32), Pine, 24, Face.Title);
        using var stem = new Pen(Pine, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var sprout = new GraphicsPath();
        sprout.AddBezier(14, 19, 13, 9, 23, 9, 28, 4);
        sprout.AddBezier(28, 4, 30, 13, 25, 20, 14, 19);
        sprout.StartFigure();
        sprout.AddBezier(14, 22, 12, 14, 7, 14, 1, 12);
        sprout.AddBezier(1, 12, 1, 19, 5, 24, 14, 22);
        using var leaf = new SolidBrush(Leaf);
        g.FillPath(leaf, sprout);
        g.DrawBezier(stem, 14, 27, 13, 22, 15, 18, 21, 13);
        g.DrawLine(stem, 14, 23, 8, 19);
        g.Restore(state);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            galleryRenderer?.Dispose();
            galleryRenderer = null;
            hints.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
