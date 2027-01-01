using System.Diagnostics;
using System.Numerics;
using Moss.Core;
using Moss.Support.Insights;
using Moss.Windows.Updates;
using Activity = Moss.Core.Activity;

namespace Moss.Windows;

internal sealed class CompanionApp : ApplicationContext
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private bool measureStartup;
    private long presented;
    private int presentedRate;
    private readonly PrivacySettings privacy;
    private readonly InsightsClient insights = new();
    private PrivacyChoices choices;
    private readonly DesktopInput input = new();
    private readonly CompanionView view = new();
    private readonly Follower follower = new();
    private readonly Outing outing = new();
    private readonly Cottage cottage = new();
    private readonly Toys toys = new();
    private readonly DirectPlay play;
    private readonly DesktopPocket pocket;
    private readonly PocketPlay pocketPlay = new();
    private readonly ExplorerHint hint = new();
    private bool heldForPocket;
    private readonly NightLamp lamp;
    private readonly PetSounds sounds = new(signal => new XAudioOutput(signal));
    private readonly MediaMonitor media = new();
    private readonly SpeechMonitor speech = new();
    private readonly Listening listening = new();
    private readonly MediaPopup player;
    private readonly PreferenceStore storage = new();
    private readonly EventWaitHandle signal;
    private readonly NotifyIcon tray = new();
    private readonly Icon icon = Program.LoadIcon();
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem pause = new();
    private readonly ToolStripMenuItem nowPlaying = new("Now playing");
    private readonly ToolStripMenuItem choose = new("Companion");
    private readonly UpdateMenu updates;
    private readonly FrameClock timer = new();
    private StudioForm? studio;
    private Preferences options;
    private bool paused, hidden, automatic;
    private double lastTick, saveAt, nextLedgeCheck, lastMotion;
    private float worldTime, lastPhase, scale;
    private Rectangle work;
    private Vector2? ground;
    private FollowerFrame lastFrame;
    private PointerSample lastSample;
    private Vector2 target;
    private MediaSnapshot? displayed;
    private Act previous;
    private Activity? afterExit;
    private Act? demoAfterExit;
    private readonly AdventureClock idle = new();
    private readonly DesktopReactions reactions = new();
    private readonly WorkAlong desk = new();
    private readonly PointerDisplay editorDisplay = new();
    private WorkSurface writingArea;
    private nint editorWindow;
    private double nextEditorCheck;
    private string? guestVoice;

    public CompanionApp(EventWaitHandle signal, string[] args)
    {
        this.signal = signal;
        play = new(toys, Cue);
        pocket = new DesktopPocket(play.FaceHandle, Cue, text =>
            tray.ShowBalloonTip(4500, "File pocket", text, ToolTipIcon.Info));
        pocket.Opened += () => insights.Count(UsageEvent.PocketOpen);
        lamp = new NightLamp();
        lamp.Switched += () =>
        {
            insights.Count(UsageEvent.LampToggle);
            Cue(SoundCue.Grab);
        };
        lamp.Unavailable += () => tray.ShowBalloonTip(5000, "Windows Night light",
            "Moss couldn't confirm the change. Open Night light settings from the Moss tray menu.", ToolTipIcon.Info);
        player = new MediaPopup(action =>
        {
            if (displayed is { } expected) media.Execute(action, expected);
        });
        // Launching a preview alone never writes a preference file.
        options = Program.Preview(storage.Load(), args);
        var store = new PrivacyStore();
        privacy = new(store, store.Load(), MossService.Available, ApplyPrivacy);
        ApplyPrivacy(privacy.Current);
        insights.Count(UsageEvent.Launch);
        measureStartup = insights.PerformanceEnabled;
        lamp.Sound += (cue, speed) =>
        {
            if (!paused && options.Sound) sounds.PlayLamp(options.Pet, cue, speed);
        };
        lamp.Position = options.NightBulbPosition;
        lamp.PositionChanged += x => Change(options with { NightBulbPosition = x });
        ConfigurePlay();
        sounds.Prepare();
        toys.React += follower.Play;
        toys.Sound += Cue;
        outing.Sound += Cue;
        menu.Items.Add("Open studio…", null, (_, _) => OpenStudio());
        var pocketMenu = menu.Items.Add("File pocket", null, (_, _) =>
            pocket.Open(view.Silhouette, work, input.DpiScale, options.ReducedMotion));
        foreach (var group in Roster.Groups)
        {
            var category = new ToolStripMenuItem(group.Key.ToString()) { Tag = group.Key };
            choose.DropDownItems.Add(category);
            foreach (var pet in group)
                category.DropDownItems.Add($"{pet.Name}  ·  {pet.Kind}", null,
                    (_, _) => Change(pet.Select(options))).Tag = pet;
        }
        menu.Items.Add(choose);
        var anime = new ToolStripMenuItem("Anime style");
        anime.Click += (_, _) => Change(options with { Anime = !options.Anime });
        menu.Items.Add(anime);
        var sculpted = new ToolStripMenuItem("Sculpted 3D");
        sculpted.Click += (_, _) => Change(options with { Sculpted = !options.Sculpted });
        menu.Items.Add(sculpted);
        menu.Items.Add(nowPlaying);
        var light = new ToolStripMenuItem("Night light");
        var switchLight = light.DropDownItems.Add("Toggle Night light", null, (_, _) => lamp.Switch());
        var showBulb = new ToolStripMenuItem("Show pull bulb");
        showBulb.Click += (_, _) => Change(options with { ShowNightBulb = !options.ShowNightBulb });
        light.DropDownItems.Add(showBulb);
        var resetLamp = light.DropDownItems.Add("Move bulb to top left", null,
            (_, _) => Change(options with { NightBulbPosition = 0 }));
        light.DropDownItems.Add("Windows Night light settings…", null, (_, _) =>
        {
            try
            {
                using var settings = Process.Start(new ProcessStartInfo("ms-settings:nightlight") { UseShellExecute = true });
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                insights.Error(e, ErrorFeature.Lamp);
                tray.ShowBalloonTip(3500, "Night light", "Open Settings → System → Display → Night light.", ToolTipIcon.Info);
            }
        });
        menu.Items.Add(light);
        MediaSnapshot? menuSession = null;
        nowPlaying.DropDownItems.Add("Show player", null, (_, _) =>
        {
            if (menuSession == null || !MediaMonitor.Matches(media.Current, menuSession)) return;
            if (studio is { IsDisposed: false, Visible: true }) studio.WindowState = FormWindowState.Minimized;
            listening.ShowFromTray(menuSession);
        });
        foreach (var action in Enum.GetValues<MediaAction>())
        {
            var item = new ToolStripMenuItem(action.ToString()) { Tag = action };
            item.Click += (_, _) =>
            {
                if (menuSession != null) media.Execute(action, menuSession);
            };
            nowPlaying.DropDownItems.Add(item);
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Follow pointer", null, (_, _) => Begin(Activity.Follow));
        AddGroup("Toys", Activity.Yarn, Activity.Football, Activity.Bubble, Activity.Butterfly);
        AddGroup("Explore", Activity.Roam, Activity.Perch, Activity.TopLeft, Activity.TopRight,
            Activity.BottomLeft, Activity.BottomRight);
        AddGroup("Home", Activity.Build, Activity.Home, Activity.ClearHouse);
        menu.Items.Add("Dance", null, (_, _) => Play(Act.Dance));
        menu.Items.Add("Say hello", null, (_, _) => Play(Act.Speak));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(pause);
        if (input.HotkeyRegistered) pause.ShortcutKeyDisplayString = "Ctrl+Alt+Shift+M";
        pause.Click += (_, _) => Toggle();
        updates = new UpdateMenu(menu, ExitThread, error => insights.Error(error, ErrorFeature.Update));
        menu.Items.Add("Exit Moss", null, (_, _) => updates.Exit());
        menu.Opening += (_, _) =>
        {
            presented = 0;
            pocket.CancelDrag();
            play.TakePocketTap();
            play.TakePocketReveal();
            pocketMenu.Text = pocket.Count == 0 ? "File pocket…" : $"File pocket ({pocket.Count})…";
            pocketMenu.Enabled = !paused && !pocket.InMenu && !view.Silhouette.IsEmpty;
            reactions.Reset();
            input.ResetWork();
            if (desk.Active) Hide();
            if (!paused) sounds.Prepare();
            pause.Text = paused ? "Resume" : "Pause";
            anime.Checked = options.Anime;
            sculpted.Checked = options.Sculpted;
            showBulb.Checked = options.ShowNightBulb;
            resetLamp.Enabled = options.NightBulbPosition > 0;
            switchLight.Enabled = !paused;
            switchLight.Text = lamp.Lit switch
            {
                true => "Turn Night light off", false => "Turn Night light on", null => "Toggle Night light"
            };
            lamp.RefreshStatus();
            var state = menuSession = media.Current;
            nowPlaying.Enabled = options.Media && !paused && state.HasPlayer;
            foreach (ToolStripMenuItem transport in nowPlaying.DropDownItems)
            {
                if (transport.Tag is not MediaAction action) continue;
                if (action == MediaAction.Toggle) transport.Text = state.Playing ? "Pause" : "Play";
                transport.Enabled = MediaMonitor.Allows(state, action);
            }
            foreach (ToolStripMenuItem category in choose.DropDownItems)
            {
                category.Checked = category.Tag is CompanionGroup group && group == Roster.Current(options).Group;
                foreach (ToolStripMenuItem item in category.DropDownItems)
                    item.Checked = item.Tag is Companion pet && pet.Matches(options);
            }
        };
        StudioMenu.Style(menu);
        tray.ContextMenuStrip = menu;
        tray.Icon = icon;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) OpenStudio(); };
        UpdateTray();
        tray.Visible = true;
        input.ToggleRequested += Toggle;
        input.PointerActivity += () =>
        {
            if (!paused && !hidden && !menu.Visible && timer.ActiveRate == 0)
                timer.SetActive(input.RefreshRate);
        };
        view.Presented += OnPresented;
        timer.Tick += Tick;
        timer.Start();
    }

    void AddGroup(string title, params Activity[] activities)
    {
        var group = new ToolStripMenuItem(title);
        foreach (Activity item in activities)
            group.DropDownItems.Add(Roster.Label(item), null, (_, _) => Begin(item));
        menu.Items.Add(group);
    }

    void UpdateTray() => tray.Text = paused ? "Moss is paused" : $"Moss  ·  {Roster.Current(options).Name}  ·  Click to customize";

    public void OpenStudio()
    {
        long start = insights.PerformanceEnabled ? Stopwatch.GetTimestamp() : 0;
        if (!paused) sounds.Prepare();
        if (studio == null || studio.IsDisposed)
        {
            studio = new StudioForm(options, Change, Play, Begin, action =>
            {
                if (!paused && options.Sound) sounds.Play(options.Pet, action, guestVoice);
            }, () => Cue(SoundCue.Rub));
            studio.ConfigurePrivacy(privacy);
        }
        studio.Show();
        studio.WindowState = FormWindowState.Normal;
        studio.Activate();
        insights.Count(UsageEvent.StudioOpen);
        if (start != 0) insights.Measure(PerformanceMetric.StudioOpen, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    void ApplyPrivacy(PrivacyChoices next)
    {
        bool firstUsage = next.Usage && !choices.Usage;
        choices = next;
        insights.Update(next.Usage, next.Diagnostics, next.Performance, paused);
        presented = 0;
        if (!insights.PerformanceEnabled) measureStartup = false;
        if (firstUsage)
        {
            insights.CountPet(Roster.Current(options));
            insights.Count(options.Sculpted ? UsageEvent.Sculpted : UsageEvent.Illustrated);
        }
    }

    void ConfigurePlay()
    {
        guestVoice = options.Guest ? Roster.Current(options).Id : null;
        ConfigureMonitors();
        SetVolume(media.Current.Playing);
        toys.Tempo = options.Tempo;
        toys.ReducedMotion = options.ReducedMotion;
        toys.Effects = options.Effects;
    }

    void ConfigureMonitors()
    {
        media.SetEnabled(options.Media && !paused);
        speech.SetEnabled(options.MicReactions && !paused);
        pocket.SetScreenshots(options.PocketScreenshots && !paused);
    }

    internal static int EffectiveVolume(Preferences options, bool playing) =>
        !options.Sound || options.Volume == 0 ? 0 :
        options.Media && playing ? Math.Max(1, options.Volume / 4) : options.Volume;

    void SetVolume(bool playing)
    {
        int volume = EffectiveVolume(options, playing);
        if (sounds.Volume != volume) sounds.Volume = volume;
    }

    void Change(Preferences next)
    {
        next = PersonalLooks.Update(options, next);
        bool petChanged = !Roster.Current(options).Matches(next);
        if (petChanged || options.Size != next.Size || options.ReducedMotion != next.ReducedMotion ||
            desk.Active && !next.WorkAlong)
            Return(pack: petChanged || options.Size != next.Size);
        else if (automatic && !next.Explore) Return();
        if (options.Sound && (!next.Sound || petChanged)) sounds.Stop();
        if (!next.WorkAlong || petChanged) input.ResetWork();
        if (!next.Reactions || petChanged) reactions.Reset();
        if (!next.Media || petChanged || next.Size != options.Size) ClearPlayer();
        bool hello = next.Sound && !options.Sound;
        if (!next.ShowNightBulb) lamp.Hide();
        else if (!options.ShowNightBulb) lamp.RefreshStatus();
        if (next.NightBulbPosition != options.NightBulbPosition) lamp.Position = next.NightBulbPosition;
        if (petChanged)
        {
            insights.Count(UsageEvent.CompanionChange);
            insights.CountPet(Roster.Current(next));
        }
        if (options.Sculpted != next.Sculpted)
            insights.Count(next.Sculpted ? UsageEvent.Sculpted : UsageEvent.Illustrated);
        options = next;
        ConfigurePlay();
        if (hello && !paused) sounds.Play(options.Pet, Act.Speak, guestVoice);
        if (studio is { IsDisposed: false }) studio.Sync(options);
        UpdateTray();
        saveAt = clock.Elapsed.TotalSeconds + .4;
        view.Invalidate();
    }

    void Save()
    {
        if (saveAt <= 0) return;
        if (!storage.Save(options, error => insights.Error(error, ErrorFeature.Storage)))
            tray.ShowBalloonTip(4000, "Moss", "Changes are active, but Windows couldn't save your preferences.", ToolTipIcon.Warning);
        saveAt = 0;
    }

    void Toggle()
    {
        if (menu.Visible) menu.Close();
        paused = !paused;
        ApplyPrivacy(choices);
        ConfigureMonitors();
        if (paused)
        {
            sounds.Stop();
            lamp.Hide();
            Hide(silence: false);
        }
        else
        {
            input.Discard();
            lamp.RefreshStatus();
        }
        UpdateTray();
        if (paused) timer.Interval = 180;
        else timer.SetActive(input.RefreshRate);
    }

    void Play(Act action)
    {
        if (paused) Toggle();
        ClearPlayer();
        input.Discard();
        if (!input.Available || input.WorkArea.IsEmpty) return;
        CheckDisplay();
        if (outing.LeaveHome())
        {
            play.Reset();
            demoAfterExit = action;
            afterExit = null;
            return;
        }
        Return();
        // Treat travel through the menus as part of selecting an action.
        // Only new movement after the demo starts should interrupt it.
        if (ground.HasValue) follower.Resume(ground.Value, scale);
        follower.Play(action);
        timer.SetActive(input.RefreshRate);
    }

    void Begin(Activity activity)
    {
        if (paused) Toggle();
        ClearPlayer();
        if (studio is { IsDisposed: false, Visible: true }) studio.WindowState = FormWindowState.Minimized;
        var sample = input.Discard();
        if (!input.Available || input.WorkArea.IsEmpty) return;
        CheckDisplay();
        Begin(activity, sample.Position, false);
    }

    void Begin(Activity activity, Vector2 pointer, bool byItself)
    {
        if (activity != Activity.ClearHouse && outing.LeaveHome())
        {
            play.Reset();
            afterExit = activity;
            demoAfterExit = null;
            automatic = byItself;
            idle.Begin(pointer, activity, byItself);
            return;
        }
        Return(activity == Activity.ClearHouse);
        idle.Begin(pointer, activity, byItself);
        automatic = byItself;
        timer.SetActive(input.RefreshRate);
        if (activity == Activity.ClearHouse) Cue(SoundCue.Drop);
        if (activity is Activity.Follow or Activity.ClearHouse) return;

        if (!byItself)
        {
            if (activity is Activity.Build or Activity.Home) insights.Count(UsageEvent.HomeStart);
            else insights.CountToy(activity);
        }
        var from = ground ?? pointer;
        if (activity is Activity.Yarn or Activity.Football or Activity.Bubble or Activity.Butterfly)
        {
            toys.Toss(activity, new((int)pointer.X, (int)pointer.Y), work, input.DpiScale, automatic: byItself);
            if (activity == Activity.Yarn) RefreshSurfaces(lastTick);
            return;
        }
        var surfaces = Ledges.Terrain(work, scale);
        var perch = activity == Activity.Perch
            ? Ledges.Find(work, from, scale, surfaces, byItself, Personality.For(options)) : null;
        nextLedgeCheck = lastTick + .35;
        outing.Start(activity, from, work, scale, options, perch, surfaces);
    }

    void RefreshSurfaces(double now)
    {
        toys.SetSurfaces(Ledges.Snapshot(work));
        nextLedgeCheck = now + .45;
    }

    void Return(bool pack = false, bool keepPanel = false)
    {
        pocket.Hide(keepPanel);
        hint.Reset();
        heldForPocket = false;
        afterExit = null;
        demoAfterExit = null;
        if (desk.Active && (desk.Surface.Area != work || desk.Surface.Dpi != input.DpiScale))
        {
            ground = null;
            view.Hide();
        }
        if (outing.Active || toys.Active || follower.Playing || play.Active || desk.Active || pocketPlay.Active)
        {
            if (ground.HasValue) follower.Resume(ground.Value, scale);
            else follower.Reset();
        }
        pocketPlay.Reset();
        desk.Reset();
        editorWindow = 0;
        outing.Stop(pack);
        if (outing.Progress == 0 && cottage.Visible) cottage.Hide();
        toys.Hide();
        play.Reset();
        automatic = false;
        idle.Reset();
    }

    void Hide(bool silence = true, bool keepProbe = false)
    {
        presented = 0;
        measureStartup = false;
        reactions.Reset();
        if (!keepProbe) input.ResetWork();
        ClearPlayer();
        if (hidden && !outing.Active && !toys.Active && !follower.Playing)
        {
            if (!keepProbe && pocket.InMenu) pocket.Hide();
            return;
        }
        hidden = true;
        media.SetSuppressed(true);
        speech.SetSuppressed(true);
        Return(keepPanel: keepProbe);
        if (silence) sounds.Stop();
        view.Hide();
        cottage.Hide();
        follower.Reset();
        lastFrame = default;
        previous = Act.Idle;
    }

    void CheckDisplay()
    {
        float nextScale = options.Size * .01f * input.DpiScale;
        if (input.WorkArea == work && nextScale == scale) return;
        if (!work.IsEmpty) ClearPlayer();
        reactions.Reset();
        // The popup belongs to its original monitor. Following an Explorer
        // drag to another display must not dismantle its drop target.
        Return(pack: true, keepPanel: true);
        work = input.WorkArea;
        scale = nextScale;
        ground = null;
        view.Invalidate();
    }

    void Tick(object? sender, EventArgs args)
    {
        double now = clock.Elapsed.TotalSeconds;
        float dt = (float)Math.Min(.1, now - lastTick);
        lastTick = now;
        if (saveAt > 0 && now >= saveAt) Save();
        if (signal.WaitOne(0)) OpenStudio();
        if (paused) return;

        var sample = input.Read(options.WorkAlong && !menu.Visible && !pocket.HandlingInput && !lamp.HoldingBulb &&
            !toys.Active && !follower.Playing && (!outing.Active || automatic) && !listening.Holding,
            options.HideFullscreen);
        var state = media.Current;
        SetVolume(state.Playing);
        bool overStudio = studio is { Visible: true, IsDisposed: false, ContainsFocus: true, WindowState: not FormWindowState.Minimized }
            && studio.Bounds.Contains((int)sample.Position.X, (int)sample.Position.Y);
        bool hiddenDisplay = input.WorkArea.IsEmpty || options.HideFullscreen && input.Fullscreen;
        sample = lamp.Update(sample, input.MonitorBounds, input.DpiScale,
            options.ShowNightBulb && !hiddenDisplay && (input.Available || input.HiddenPointer),
            options.ReducedMotion, now, dt);
        view.Light = lamp.Light;
        bool suppressed = hiddenDisplay || overStudio && !follower.Playing && !lamp.HoldingBulb;
        // Windows often hides its pointer while writing. Keep listening for
        // confirmed changes on this desktop, even while no pet is visible.
        bool typingHidden = input.HiddenPointer && (input.Edit is { Confirmed: true, Recent: true } || desk.Active);
        bool draggingFiles = (pocket.TrackingDrag || pocket.InMenu) && (sample.Held & Buttons.Left) != 0;
        if (suppressed || !input.Available && !typingHidden && !draggingFiles)
        {
            // A studio preview may already have queued audio this frame.
            Hide(silence: !overStudio, keepProbe: !suppressed && input.HiddenPointer);
            if (lamp.Active) timer.SetActive(input.RefreshRate);
            else timer.Interval = 45;
            return;
        }
        if (menu.Visible)
        {
            if (lamp.Active) timer.SetActive(input.RefreshRate);
            else timer.Interval = 45;
            return;
        }
        if (sample.Position != lastSample.Position)
        {
            if (now - lastMotion > 12) sounds.Prepare();
            lastMotion = now;
        }
        if (!desk.Active) CheckDisplay();
        if (!input.Available && !draggingFiles)
        {
            // While the cursor is hidden an initial edit can prime the
            // desk, but should never draw the ordinary pointer follower.
            if (!desk.Active && !hidden) Hide(keepProbe: true);
            if (!Work(sample, dt, now, out var working))
            {
                if (!hidden) Hide(keepProbe: true);
                if (lamp.Active) timer.SetActive(input.RefreshRate);
                else timer.Interval = 30;
                return;
            }
            lastFrame = working;
        }
        if (hidden)
        {
            hidden = false;
            media.SetSuppressed(false);
            speech.SetSuppressed(false);
        }
        var directSample = play.Read(sample);
        if (!lamp.HoldingBulb) sample = directSample;
        var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
        var dpi = desk.Active ? desk.Surface.Dpi : input.DpiScale;
        bool availablePocket = PocketAvailable;
        bool offerPocket = availablePocket && CanPet(lastFrame) && !listening.Open;
        bool tapped = play.TakePocketTap();
        bool reveal = play.TakePocketReveal();
        // Patting and automatic announcements can wait for an idle pose.
        // A deliberate secondary click works during a gesture or typing too.
        pocket.Read(sample, offerPocket && !play.HasPriority(point), availablePocket && tapped,
            view.Silhouette, desk.Active ? desk.Surface.Area : work, dpi, options.ReducedMotion, now, dt,
            reveal: reveal, interacting: play.Touching,
            canInvite: availablePocket && (reveal || pocket.Holding || offerPocket && !input.Typing));
        // The popup stays put while the pet circles it. Its clicks,
        // scrolling and OLE drags belong to the file list, never to the paws.
        if (pocket.InMenu && play.Active) play.Reset();
        if (pocket.InMenu || tapped)
            sample = new PointerSample(sample.Position);
        float voice = options.MicReactions ? speech.Level : 0;
        if (voice > 0) sample = sample with { Speaking = true };
        bool hold = pocket.Holding || play.HoldingPocket;
        if (heldForPocket && !hold && ground.HasValue && !outing.Active && !desk.Active)
        {
            follower.Resume(ground.Value, scale);
            idle.Reset();
        }
        heldForPocket = hold;
        if (heldForPocket && listening.Holding) listening.Dismiss();
        var wasHolding = listening.Holding;
        bool direct = lamp.HoldingBulb || play.PatPressed || play.HasPriority(point) && !listening.Open;
        if (direct && wasHolding) listening.Dismiss();
        bool wasWearing = listening.Wearing;
        if (options.Media && !heldForPocket && !pocket.InMenu)
            listening.Update(state, sample, play.OverHeadphones(point) ? view.Headphones : Rectangle.Empty, view.Silhouette,
                player.Visible ? player.Bounds : Rectangle.Empty, dpi, now, dt, options.ReducedMotion);
        if (wasWearing != listening.Wearing) view.Invalidate();
        if (!listening.Open && player.Visible)
        {
            player.Hide();
            displayed = null;
        }
        if (wasHolding && !listening.Holding && !outing.Active && !toys.Active && !play.Active &&
            !desk.Active && ground.HasValue)
        {
            // Rejoining from the popup shouldn't look like a fast pointer flick.
            follower.Resume(ground.Value, scale);
            idle.Reset();
        }
        // A tray request can open the player without a button edge this tick.
        bool allowHint = !hold && offerPocket && !pocket.InMenu && !outing.Active && !play.Active && !listening.Holding &&
            !sample.Busy && (sample.Held | sample.Pressed) == Buttons.None && sample.Wheel == 0;
        if (!allowHint)
        {
            if (hint.Shifted && ground.HasValue && !outing.Active && !desk.Active && !follower.Playing)
                follower.Resume(ground.Value, scale, ignoreHeld: hold);
            hint.Reset();
        }
        worldTime += dt * options.Tempo * .01f;
        if (!heldForPocket && input.Available && (!listening.Holding || ground == null || desk.Active))
        {
            lastFrame = Advance(sample, dt, now);
            // Only a fresh follower step needs the offset. An approach can
            // start inside Advance and already holds the last visible frame.
            if (allowHint && !desk.Active && !outing.Active && !toys.Active && !play.Active)
            {
                var body = view.Silhouette;
                if (!pocket.Badge.IsEmpty) body = Rectangle.Union(body, pocket.Badge);
                lastFrame = hint.Update(lastFrame, point, body, work, dpi, now, now - lastMotion, dt, options.ReducedMotion);
            }
            else if (hint.Shifted) hint.Reset();
        }
        else presented = 0; // A held pose deliberately reuses the last frame.
        var next = pocket.React(lastFrame, worldTime, options.ReducedMotion);
        if (voice > 0)
            next = next with { Pose = next.Pose with { Speech = options.ReducedMotion ? .68f : voice } };
        if (listening.Wearing)
            next = next with { Pose = next.Pose with { Listening = true, Beat = listening.Beat } };
        ground = next.Origin;
        lastSample = sample;
        // A tap reaches from where the pet is standing. Pin the rendered paw
        // to the pointer only while a drag eases in or out, or for a toy hit.
        bool paw = next.Pose.Action is Act.Left or Act.Right or Act.Both or Act.Drag;
        var reaction = reactions.Update(now, sample, next.Pose, options, input.Typing || sample.Speaking,
            play.Active || follower.Playing || toys.Active || outing.Active || listening.Wearing ||
            listening.Holding || desk.Active || pocketPlay.Active || heldForPocket || next.Contact > 0);
        var area = desk.Active ? desk.Surface.Area : work;
        dpi = desk.Active ? desk.Surface.Dpi : input.DpiScale;
        var contact = paw ? toys.PawTarget(follower.GripPoint, next.Pose.Heading, follower.Grip) : target;
        view.Pocket = pocket.Pose;
        view.Update(paw ? next with { Contact = follower.Grip } : next,
            contact, area, dpi, options, now, outing.Inside, desk.Frame, reaction);
        if (outing.Progress > 0)
        {
            cottage.Show(options.Pet, new(outing.Door.X, outing.Door.Y), work, scale,
                outing.Progress, worldTime, options.ReducedMotion, outing.Inside, options.Decor, next.Pose);
        }
        else if (cottage.Visible) cottage.Hide();
        UpdateTargets();
        if (listening.Open)
        {
            player.Present(state, listening.Anchor, area, dpi, options.ReducedMotion);
            displayed = state;
        }
        bool quiet = !lamp.Active && !pocket.Active && !toys.Active && !desk.Active && !play.Active && !listening.Open &&
            !follower.Playing && reaction.Kind == ReactionKind.None && now - lastMotion > .8 &&
            (sample.Held | sample.Pressed) == Buttons.None && sample.Wheel == 0 &&
            next.Pose.Speed < 3 && next.Pose.TravelWeight < .02f;
        if (quiet && next.Pose.Action is Act.Sleep or Act.Sit or Act.Lie or Act.Idle)
            timer.Interval = next.Pose.Action == Act.Sleep && !listening.Wearing ? 45 : 25;
        else timer.SetActive(desk.Active ? editorDisplay.RefreshRate : input.RefreshRate);
    }

    void OnPresented()
    {
        UpdateTargets();
        if (!insights.PerformanceEnabled) return;
        if (measureStartup)
        {
            insights.Measure(PerformanceMetric.Startup, clock.Elapsed.TotalMilliseconds);
            measureStartup = false;
        }
        // Compare only consecutive active presentations. Static poses, sleep
        // and reduced-rate idle frames have intentionally different budgets.
        int hz = timer.ActiveRate;
        if (hz <= 0 || hidden || menu.Visible || heldForPocket || listening.Holding || !view.PresentedFullRate)
        {
            presented = 0;
            return;
        }
        long now = Stopwatch.GetTimestamp();
        if (presented != 0 && presentedRate == hz)
            insights.Frame(Stopwatch.GetElapsedTime(presented, now).TotalMilliseconds, 1000d / hz);
        presented = now;
        presentedRate = hz;
    }

    // Input can change between poses, and a new pose can move the hit
    // surfaces between input ticks. Keep both aligned with the visible DIB.
    void UpdateTargets()
    {
        if (cottage.Visible) cottage.PlaceBehind(view.Handle);
        bool available = listening.Interactive && !pocket.Holding && !pocket.InMenu &&
            (listening.Holding || lastFrame.Contact == 0);
        bool canPet = CanPet(lastFrame) && !pocket.InMenu;
        var hit = pocket.Show(view, desk.Active ? desk.Surface.Area : work, desk.Active ? desk.Surface.Dpi : input.DpiScale,
            options.ReducedMotion, PocketAvailable);
        play.Show(view.Head, lastSample, canPet, listening.Open, available ? view.Headset : default, cottage.Lip, hit);
    }

    void ClearPlayer()
    {
        listening.Reset();
        displayed = null;
        if (player.Visible) player.Hide();
    }

    bool PocketAvailable => ground.HasValue && !lamp.HoldingBulb && !pocket.InMenu && !view.Silhouette.IsEmpty;

    bool CanPet(FollowerFrame frame) =>
        !lamp.HoldingBulb && !desk.Active && !toys.Active && !follower.Playing && (!outing.Active || outing.Resting) &&
        frame.Contact == 0 && frame.Pose.Action is not (Act.Drag or Act.Left or Act.Right or Act.Both);

    FollowerFrame Advance(PointerSample sample, float dt, double now)
    {
        var panel = pocket.PanelBounds;
        bool circle = !panel.IsEmpty && work.IntersectsWith(panel) && ground.HasValue &&
            !lamp.HoldingBulb && !toys.Active && !follower.Playing;
        if (circle && outing.Active) Return(keepPanel: true);
        if (!circle && pocketPlay.Active)
        {
            pocketPlay.Reset();
            if (ground.HasValue) follower.Resume(ground.Value, scale, ignoreHeld: true);
            idle.Reset();
        }
        // Only the globe owns this gesture. Leave other activities once,
        // then follow the hand without feeding the masked click to them.
        if (lamp.HoldingBulb)
        {
            if (outing.Active || toys.Active || desk.Active || play.Active || follower.Playing)
            {
                Return();
                CheckDisplay();
            }
            idle.Reset();
            target = sample.Position;
            var reach = follower.HoldAt(target, options, dt, input.DpiScale, input.MonitorBounds);
            SoundFrame(reach.Pose);
            return reach;
        }

        if (outing.WatchingWindows && now >= nextLedgeCheck)
        {
            nextLedgeCheck = now + .35;
            if (outing.RefreshWindows(Ledges.Terrain(work, scale))) play.Reset();
        }

        if (ground.HasValue && CanPet(lastFrame) && !pocket.InMenu)
        {
            bool stopped = play.Active;
            if (play.TryPet(sample, view.Head, lastFrame,
                options, input.DpiScale, dt, now, out var touch))
            {
                if (!outing.Active) idle.Reset();
                else if (play.Touching) idle.Begin(sample.Position, outing.Current, automatic);
                target = sample.Position;
                SoundFrame(touch.Pose, play.Touching ? play.Started : null);
                return touch;
            }
            if (stopped && !outing.Active)
                follower.Resume(ground.Value, scale, ignoreHeld: sample.Pressed == Buttons.None);
        }

        if (outing.Leaving && automatic && afterExit.HasValue &&
            idle.Interrupted(sample, input.DpiScale, dt, false, input.Typing || sample.Speaking))
        {
            // Finish stepping out, but don't toss a surprise toy over new work.
            automatic = false;
            afterExit = null;
        }
        if (outing.Active && !outing.Leaving)
        {
            var head = view.Head;
            Vector2? goal = head.IsEmpty ? null : new(head.Left + head.Width / 2f, head.Top + head.Height / 2f);
            if (idle.Interrupted(sample, input.DpiScale, dt, outing.Resting, input.Typing || automatic && sample.Speaking, goal))
            {
                if (!outing.LeaveHome()) Return();
                else idle.Reset();
            }
        }
        // Toys distinguish an approaching hand from retreat. Let a player
        // catch a surprise ball instead of cancelling it on the first motion.
        else if (automatic && toys.Active && input.Typing) Return();
        if (Work(sample, dt, now, out var typing)) return typing;
        if (circle && ground.HasValue)
        {
            idle.Reset();
            target = sample.Position;
            // Repeated laps should stay quiet while the user manages files.
            return pocketPlay.Step(panel, work, input.DpiScale, options, lastFrame, dt);
        }
        if ((!outing.Active || automatic && outing.Resting) &&
            idle.Next(sample, dt, input.DpiScale, input.Typing || sample.Speaking || pocket.InMenu ||
            reactions.Pressure || toys.Active || follower.Playing,
            options, outing.Progress == 1) is Activity activity && activity != outing.Current)
            Begin(activity, sample.Position, true);

        FollowerFrame next;
        if (outing.Active)
        {
            next = outing.Step(dt * options.Tempo * .01f);
            if (!outing.Active)
            {
                follower.Resume(next.Origin, scale);
                idle.Reset();
                ground = next.Origin;
                if (afterExit is Activity activityToStart) Begin(activityToStart, sample.Position, automatic);
                else if (demoAfterExit is Act action)
                {
                    demoAfterExit = null;
                    follower.Play(action);
                }
                else automatic = false;
            }
        }
        else
        {
            if (toys.Active)
            {
                if (toys.Kind == Activity.Yarn && now >= nextLedgeCheck) RefreshSurfaces(now);
                sample = toys.Update(sample, dt, work, input.DpiScale, ground ?? sample.Position, scale);
                if (!toys.Active)
                {
                    idle.Reset();
                    automatic = false;
                }
            }
            // The reaction controller debounces the Windows wait cursor.
            next = follower.Step(sample with { Busy = false }, options, dt, input.DpiScale);
            if (next.Pose.Action == Act.Jump && next.Pose.Lift > 0 && !options.ReducedMotion)
                next = next with { Origin = next.Origin - Vector2.UnitY * (Choreography.JumpHeight * next.Pose.Lift * scale) };
        }
        SoundFrame(next.Pose);
        target = sample.Toy && next.Pose.Action is Act.Pounce or Act.Kick ? toys.Contact : sample.Position;
        return next;
    }

    bool Work(PointerSample sample, float dt, double now, out FollowerFrame next)
    {
        next = default;
        var edit = input.Edit;
        if (!desk.Active && (!edit.Confirmed || outing.Active || toys.Active || follower.Playing ||
            play.Active || lastFrame.Contact > 0 || follower.Grip > 0))
        {
            desk.Reset();
            editorWindow = 0;
            return false;
        }
        if (edit.Confirmed && (editorWindow != edit.Foreground || now >= nextEditorCheck))
        {
            var anchor = edit.Anchor;
            editorDisplay.Update(new(anchor.Left + anchor.Width / 2, anchor.Top + anchor.Height / 2),
                Environment.TickCount64, options.HideFullscreen);
            writingArea = options.HideFullscreen && editorDisplay.Fullscreen ? default :
                new(PointerDisplay.Client(edit.Foreground), editorDisplay.WorkArea, editorDisplay.DpiScale);
            editorWindow = edit.Foreground;
            nextEditorCheck = now + .18;
        }
        var prior = desk.Active ? desk.Surface : default;
        var start = ground.HasValue && !hidden ? lastFrame :
            new FollowerFrame(ground ?? sample.Position, new Pose(), 0);
        if (desk.TryStep(edit, writingArea, sample, options, start, now, dt, out next))
        {
            pocketPlay.Reset();
            if (prior == default)
            {
                play.Reset();
                idle.Reset();
            }
            target = sample.Position;
            previous = Act.Sit;
            return true;
        }
        if (prior != default)
        {
            idle.Reset();
            CheckDisplay();
            if (prior.Area == work && ground.HasValue) follower.Resume(ground.Value, scale);
            else
            {
                ground = null;
                follower.Reset();
                view.Hide();
            }
        }
        return false;
    }

    void Cue(SoundCue cue)
    {
        if (!paused && options.Sound) sounds.Play(options.Pet, cue, guestVoice);
    }

    void SoundFrame(Pose pose, bool? gestureStarted = null)
    {
        if (options.Sound && (!input.Typing || gestureStarted == true || follower.Playing))
        {
            bool stride = pose.Action is Act.Walk or Act.Run or Act.Bound;
            if (stride && pose.Travel != TravelMode.Ground)
            {
                if (pose.Action != previous || MathF.Abs(pose.Phase - lastPhase) > MathF.PI)
                    Cue(pose.Travel == TravelMode.Fly ? SoundCue.Flutter :
                        pose.Travel == TravelMode.Grip ? SoundCue.Grab : SoundCue.Step);
            }
            else if (gestureStarted ?? pose.Action != previous) sounds.Play(options.Pet, pose.Action, guestVoice);
            else if (stride && pose.Phase < lastPhase) Cue(SoundCue.Step);
        }
        previous = pose.Action;
        lastPhase = pose.Phase;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            updates.Dispose();
            view.Presented -= OnPresented;
            Save();
            insights.Dispose();
            tray.Visible = false;
            timer.Dispose();
            studio?.Dispose();
            input.Dispose();
            player.Dispose();
            media.Dispose();
            speech.Dispose();
            pocket.Dispose();
            view.Dispose();
            lamp.Dispose();
            play.Dispose();
            sounds.Dispose();
            toys.Dispose();
            cottage.Dispose();
            tray.Dispose();
            menu.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
