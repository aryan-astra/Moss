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
        new("Companions", 121), new("Play", 62), new("Settings", 92), new("Looks", 76), new("Contact", 89)
    ];
    private readonly StudioPage[] pages = [
        new("Companions", "Browse by family and choose a rendering style."),
        new("Play", "Choose an activity to play on your desktop."),
        new("Settings", "Changes apply instantly.")
    ];
    private readonly PetScene scene = new();
    private readonly ActionPicker actions;
    private Act lastAction;
    private PetRenderer? galleryRenderer;
    private readonly ToolTip hints = new() { ShowAlways = true };
    private readonly Icon icon;
    private Preferences options;
    private int currentTab;
    private float fitScale = 1;
    private Action? prepareContact;

    public StudioForm(Preferences initial, Action<Preferences> changed, Action<Act> play, Action<Activity> activity,
        Action<Act>? previewSound = null, Action? rub = null, ContactClient? contactClient = null)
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

        var bar = new Panel { AccessibleName = "Studio sections", AccessibleRole = AccessibleRole.PageTabList };
        Place(this, bar, X, 19, Content - 44, 36);
        int x = 0;
        foreach (var tab in tabs)
        {
            int index = Array.IndexOf(tabs, tab);
            Place(bar, tab, x, 0, tab.DesignWidth, 36);
            x += tab.DesignWidth + 4;
            tab.AccessibleDescription = $"Ctrl+{index + 1}";
            hints.SetToolTip(tab, $"{tab.Text}    Ctrl+{index + 1}");
            tab.Click += (_, _) => SelectPage(index);
        }
        foreach (var page in pages) Place(this, page, X, 84, Content, 509);
        AddCompanions(pages[0]);
        AddActivities(pages[1], activity);
        AddSettings(pages[2]);
        AddLooks();
        // Allocate the text editors only when Contact is first visited.
        Place(this, contact, X, 84, Content, 509);
        prepareContact = () =>
        {
            var first = positions.Count;
            AddContact(contactClient ?? new ContactClient());
            FitControls(first);
        };
        SelectPage(0);

        var backgrounds = new Panel { AccessibleName = "Preview backgrounds", AccessibleRole = AccessibleRole.Grouping };
        Place(this, backgrounds, 42, 10, 240, 40);
        foreach (var (name, tint) in PreviewBackground.Choices)
        {
            int index = backgrounds.Controls.Count;
            var choice = new PreviewBackground(name, tint) { Checked = index == 0, TabStop = index == 0 };
            choice.Click += (_, _) => scene.SetBackground(tint);
            hints.SetToolTip(choice, $"Preview on {name.ToLowerInvariant()}");
            Place(backgrounds, choice, index * 40, 0, 40, 40);
        }
        Place(this, scene, 0, 53, LeftPane, 363);
        scene.Gesture += Sound;
        scene.Rub += () => { if (options.Sound) rub?.Invoke(); };
        var headphones = new HeadphonePreview();
        headphones.CheckedChanged += (_, _) => scene.Headphones = headphones.Checked;
        hints.SetToolTip(headphones, headphones.AccessibleDescription);
        var send = new StudioButton("Play on desktop") { Primary = true };
        var more = new StudioMore();
        actions = new ActionPicker(action =>
        {
            more.SetTyping(!action.HasValue);
            send.Enabled = action.HasValue;
            send.Text = send.AccessibleName = action.HasValue ? "Play on desktop" : "Preview only";
            if (action is Act selected)
            {
                bool returning = scene.WorkPreview && selected == lastAction;
                scene.Action = selected;
                if (!returning) Sound(selected);
            }
            else
            {
                if (!scene.WorkPreview) lastAction = scene.Action;
                scene.PreviewWork();
            }
        });
        Place(this, actions, 28, 445, 216, 42);
        Place(this, headphones, 254, 445, 42, 42);
        send.Click += (_, _) => { if (!scene.WorkPreview) play(scene.Action); };
        Place(this, send, 28, 499, 268, 46);
        more.Keyboard.Click += (_, _) =>
        {
            if (scene.WorkPreview) actions.SelectAction(lastAction);
            else
            {
                actions.SelectAction(null);
                scene.Focus();
            }
        };
        var github = new StudioShortcut(StudioTool.GitHub, "Star on GitHub", "https://github.com/aryan-astra/Moss")
        {
            AccessibleDescription = "Open the Moss repository on GitHub."
        };
        var donate = new StudioShortcut(StudioTool.Donate, "Donate", "https://buymeacoffee.com/ryanlovescaffeine")
        {
            AccessibleDescription = "Support Moss on Buy Me a Coffee."
        };
        Place(this, github, 28, 552, github.DesignWidth, 36);
        Place(this, donate, 28 + github.DesignWidth + 8, 552, donate.DesignWidth, 36);
        hints.SetToolTip(github, github.AccessibleDescription);
        hints.SetToolTip(donate, donate.AccessibleDescription);
        AccessibleDescription = "Choose your companion and try an action in the preview. " +
            "Press Ctrl+Tab to switch pages, F1 for gestures and shortcuts or Escape to close the studio.";
        hints.SetToolTip(actions, actions.AccessibleDescription);
        hints.SetToolTip(send, "Play the selected action on your desktop.");
        // Keep keyboard focus on the currently selected tab when opening.
        Place(this, more, X + 464, 19, 36, 36);
        hints.SetToolTip(more, more.AccessibleDescription);

        Bind(initial);
        Fit(Screen.FromPoint(Cursor.Position).WorkingArea);
        ResumeLayout();

        void Sound(Act action)
        {
            if (options.Sound) previewSound?.Invoke(action);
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
        if (index == 4 && prepareContact != null)
        {
            prepareContact();
            prepareContact = null;
        }
        contact.Visible = index == 4;
    }

    private void AddCompanions(StudioPage page)
    {
        var filters = new Panel { AccessibleName = "Companion groups", AccessibleRole = AccessibleRole.Grouping };
        Place(page, filters, 0, 0, Content, 32);
        var grids = new List<(CompanionGroup Group, GroupChoice Filter, Panel Grid)>();
        const int gap = 4;
        int widthPerGroup = (Content + gap) / Roster.Groups.Count - gap;
        foreach (var group in Roster.Groups)
        {
            var filter = new GroupChoice(group.Key, group.Count(), widthPerGroup);
            Place(filters, filter, grids.Count * (widthPerGroup + gap), 0, widthPerGroup, 32);
            filter.Click += (_, _) => Browse(group.Key);
            var grid = new Panel { AccessibleName = group.Key + " companions", AccessibleRole = AccessibleRole.Grouping };
            Place(page, grid, 0, 50, Content, 349);
            grids.Add((group.Key, filter, grid));
            int columns = group.Count() is <= 6 or 9 ? 3 : 4;
            int rows = Math.Max(2, (group.Count() + columns - 1) / columns);
            int width = (Content + 7) / columns - 7, height = (349 + 6) / rows - 6;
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

        var renderers = new Panel { AccessibleName = "Rendering mode", AccessibleRole = AccessibleRole.Grouping };
        Place(page, renderers, 0, 425, 260, 36);
        foreach (bool sculpted in new[] { false, true })
        {
            var choice = new RenderChoice(sculpted);
            Place(renderers, choice, sculpted ? 130 : 0, 0, 130, 36);
            hints.SetToolTip(choice, choice.AccessibleDescription);
            choice.Click += (_, _) => Apply(options with { Sculpted = sculpted });
            bindings.Add(value => choice.Checked = choice.TabStop = value.Sculpted == sculpted);
        }
        var styles = new Panel { AccessibleName = "Companion style", AccessibleRole = AccessibleRole.Grouping };
        Place(page, styles, 280, 425, 220, 36);
        foreach (bool anime in new[] { false, true })
        {
            var choice = new StyleChoice(anime);
            Place(styles, choice, anime ? 110 : 0, 0, 110, 36);
            choice.Click += (_, _) => Apply(options with { Anime = anime });
            bindings.Add(value => choice.Checked = choice.TabStop = value.Anime == anime);
        }
        var customize = new StudioShortcut(StudioTool.Looks, "Colors, outfits and home")
        {
            AccessibleDescription = "Open Looks to customize your companion. Ctrl+4."
        };
        customize.Click += (_, _) => { SelectPage(3); tabs[3].Focus(); };
        Place(page, customize, 125, 465, 250, 36);
        hints.SetToolTip(customize, customize.AccessibleDescription);
    }

    private void AddActivities(StudioPage page, Action<Activity> trigger)
    {
        page.Section("Movement", 0, () => "Plays on the desktop");
        Row(36, 76, Activity.Follow, Activity.Roam, Activity.Perch);
        page.Section("Toys", 132);
        Row(164, 82, Activity.Yarn, Activity.Football, Activity.Bubble, Activity.Butterfly);
        page.Section("Visit a corner", 266);
        Row(300, 44, Activity.TopLeft, Activity.TopRight, Activity.BottomLeft, Activity.BottomRight);
        page.Section("Home", 371, () => Roster.Home(options.Pet));
        Row(405, 76, Activity.Build, Activity.Home, Activity.ClearHouse);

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
                    _ => Roster.Label(kind)
                };
                var button = new ActivityButton(kind, title, width, h);
                hints.SetToolTip(button, kind switch
                {
                    Activity.Yarn or Activity.Football => "Click to tap. Drag and release to toss.",
                    Activity.Bubble => "Click any bubble to pop it, or let your pet chase the bubbles.",
                    Activity.Butterfly => "Hold to catch the butterfly. Release to let it fly.",
                    _ => Roster.Label(kind)
                });
                button.Click += (_, _) => trigger(kind);
                Place(page, button, x, y, width, h);
            }
        }
    }

    private void AddSettings(StudioPage page)
    {
        page.Section("Motion and sound", 0);
        AddSlider("Size", 36, 160, " px", 28, p => p.Size, n => options with { Size = n });
        AddSlider("Cursor gap", 0, 80, " px", 62, p => p.Gap, n => options with { Gap = n });
        AddSlider("Response", 40, 200, "%", 96, p => p.Speed, n => options with { Speed = n });
        AddSlider("Tempo", 50, 150, "%", 130, p => p.Tempo, n => options with { Tempo = n });
        AddSlider("Volume", 0, 100, "%", 164, p => p.Volume, n => options with { Volume = n });

        page.Section("Behavior", 206);
        var privacyButton = new LookButton("Privacy and reports", 180)
        {
            AccessibleDescription = "Choose which optional reports to share or open Contact."
        };
        hints.SetToolTip(privacyButton, privacyButton.AccessibleDescription);
        privacyButton.Click += (_, _) => ShowPrivacy();
        Place(page, privacyButton, 320, 199, 180, 34);
        AddSwitch("Idle adventures", 0, 234, p => p.Explore, b => options with { Explore = b },
            "Let your companion explore when the pointer is still.");
        AddSwitch("Sound", 1, 234, p => p.Sound, b => options with { Sound = b });
        AddSwitch("Reactions", 0, 274, p => p.Reactions, b => options with { Reactions = b },
            "React to a busy pointer, high CPU or memory use, and waking from a nap. Reduce motion pauses these reactions.");
        AddSwitch("Reduce motion", 1, 274, p => p.ReducedMotion, b => options with { ReducedMotion = b });
        AddSwitch("Work along", 0, 314, p => p.WorkAlong, b => options with { WorkAlong = b },
            "Your companion types along in supported editors. Moss checks editing activity locally without reading text and skips password fields.");
        AddSwitch("Hide in full screen", 1, 314, p => p.HideFullscreen, b => options with { HideFullscreen = b });
        AddSwitch("Mic reactions", 0, 354, p => p.MicReactions, b => options with { MicReactions = b },
            "Animate speech using sound levels when another app is using your microphone. Moss never records audio.");
        AddSwitch("Pocket screenshots", 1, 354, p => p.PocketScreenshots, b => options with { PocketScreenshots = b },
            "Add new Windows screenshots and Snipping Tool captures to the file pocket. Clipboard snips are temporary.");

        page.Section("Appearance", 400);
        AddSwitch("Outline", 0, 428, p => p.Outline, b => options with { Outline = b });
        AddSwitch("Particles", 1, 428, p => p.Effects, b => options with { Effects = b });
        AddSwitch("Headphones", 0, 468, p => p.Media, b => options with { Media = b },
            "Show headphones during playback. Click them to open media controls.");
        AddSwitch("Night light bulb", 1, 468, p => p.ShowNightBulb, b => options with { ShowNightBulb = b },
            "Tug the bulb sharply downward to switch Windows Night light. Slide its ridged plate along the top edge.");
    }

    private void AddSlider(string name, int min, int max, string unit, int y,
        Func<Preferences, int> read, Func<int, Preferences> write)
    {
        var slider = new StudioSlider(name, min, max, unit, n => Apply(write(n)));
        Place(pages[2], slider, 0, y, Content, 34);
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
        // A local edit comes back through the desktop preference listener.
        // Its controls already show that value, including during slider drags.
        if (value != options) Bind(value);
    }

    private void Bind(Preferences value)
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
        Bind(value);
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
        fitScale = scale;
        SuspendLayout();
        ClientSize = new Size(Scaled(CanvasWidth), Scaled(CanvasHeight));
        FitControls(0);
        ResumeLayout();
        Invalidate(true);
    }

    private int Scaled(int value) => (int)MathF.Round(value * fitScale);

    private void FitControls(int first)
    {
        // Scale edges instead of rounding the origin and size separately. At
        // fractional DPI that sum can put the last row a pixel outside its panel.
        for (int i = first; i < positions.Count; ++i)
        {
            var (control, rect) = positions[i];
            var parent = control.Parent!.ClientSize;
            control.Bounds = Rectangle.FromLTRB(Scaled(rect.Left), Scaled(rect.Top),
                Math.Min(parent.Width, Scaled(rect.Right)), Math.Min(parent.Height, Scaled(rect.Bottom)));
        }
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
        if (keyData == Keys.F1)
        {
            StudioMore.ShowGuide(this);
            return true;
        }
        if (keyData == Keys.Escape && scene.WorkPreview)
        {
            actions.SelectAction(lastAction);
            return true;
        }
        bool inTabs = tabs[currentTab].Focused;
        int next = keyData switch
        {
            Keys.Control | Keys.D1 => 0,
            Keys.Control | Keys.D2 => 1,
            Keys.Control | Keys.D3 => 2,
            Keys.Control | Keys.D4 => 3,
            Keys.Control | Keys.D5 => 4,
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
        g.DrawLine(rule, X, 56, X + Content, 56);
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
