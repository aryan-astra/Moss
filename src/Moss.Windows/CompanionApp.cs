using System.Diagnostics;
using System.Numerics;
using Moss.Core;
using Moss.Windows.Updates;
using Activity = Moss.Core.Activity;

namespace Moss.Windows;

internal sealed class CompanionApp : ApplicationContext
{
    private readonly DesktopInput input = new();
    private readonly CompanionView view = new();
    private readonly Follower follower = new();
    private readonly Outing outing = new();
    private readonly Cottage cottage = new();
    private readonly Toys toys = new();
    private readonly DirectPlay play;
    private readonly PetSounds sounds = new(signal => new XAudioOutput(signal));
    private readonly MediaMonitor media = new();
    private readonly Listening listening = new();
    private readonly MediaPopup player;
    private readonly PreferenceStore storage = new();
    private readonly EventWaitHandle signal;
    private readonly NotifyIcon tray = new();
    private readonly Icon icon = Program.LoadIcon();
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem pause = new();
    private readonly ToolStripMenuItem nowPlaying = new("Now playing…");
    private readonly ToolStripMenuItem choose = new("Companion");
    private readonly UpdateMenu updates;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private StudioForm? studio;
    private Preferences options;
    private bool paused, hidden, automatic;
    private double lastTick, saveAt, nextLedgeCheck, lastMotion;
    private float worldTime, lastPhase, scale;
    private Rectangle work;
    private Vector2? ground, perch;
    private FollowerFrame lastFrame;
    private PointerSample lastSample;
    private Vector2 target;
    private MediaSnapshot? displayed;
    private Act previous;
    private Activity? afterExit;
    private Act? demoAfterExit;
    private readonly AdventureClock idle = new();

    public CompanionApp(EventWaitHandle signal, string[] args)
    {
        this.signal = signal;
        play = new(toys, Cue);
        player = new MediaPopup(action =>
        {
            if (displayed is { } expected) media.Execute(action, expected);
        });
        // Launching a preview alone never writes a preference file.
        options = Program.Preview(storage.Load(), args);
        ConfigurePlay();
        sounds.Prepare();
        toys.React += follower.Play;
        toys.Sound += Cue;
        outing.Sound += Cue;
        menu.Items.Add("Open studio…", null, (_, _) => OpenStudio());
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
        nowPlaying.Click += (_, _) =>
        {
            if (studio is { IsDisposed: false, Visible: true }) studio.WindowState = FormWindowState.Minimized;
            listening.ShowFromTray();
        };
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
        updates = new UpdateMenu(menu, ExitThread);
        menu.Items.Add("Exit Moss", null, (_, _) => updates.Exit());
        menu.Opening += (_, _) =>
        {
            if (!paused) sounds.Prepare();
            pause.Text = paused ? "Resume" : "Pause";
            anime.Checked = options.Anime;
            sculpted.Enabled = !options.Guest;
            sculpted.Checked = options.Sculpted && !options.Guest;
            var state = media.Current;
            nowPlaying.Enabled = options.Media && !paused && (state.Playing || state.CanToggle);
            foreach (ToolStripMenuItem category in choose.DropDownItems)
            {
                category.Checked = category.Tag is CompanionGroup group && group == Roster.Current(options).Group;
                foreach (ToolStripMenuItem item in category.DropDownItems)
                    item.Checked = item.Tag is Companion pet && pet.Matches(options);
            }
        };
        tray.ContextMenuStrip = menu;
        tray.Icon = icon;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) OpenStudio(); };
        UpdateTray();
        tray.Visible = true;
        input.ToggleRequested += Toggle;
        view.Presented += UpdateTargets;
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
        if (!paused) sounds.Prepare();
        if (studio == null || studio.IsDisposed)
            studio = new StudioForm(options, Change, Play, Begin, action =>
            {
                if (!paused && options.Sound) sounds.Play(options.Pet, action, options.Breed);
            }, () => Cue(SoundCue.Rub));
        studio.Show();
        studio.WindowState = FormWindowState.Normal;
        studio.Activate();
    }

    void ConfigurePlay()
    {
        media.SetEnabled(options.Media && !paused);
        SetVolume(media.Current.Playing);
        toys.Tempo = options.Tempo;
        toys.ReducedMotion = options.ReducedMotion;
        toys.Effects = options.Effects;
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
        bool petChanged = !Roster.Current(options).Matches(next);
        if (petChanged || options.Size != next.Size || options.ReducedMotion != next.ReducedMotion)
            Return(pack: petChanged || options.Size != next.Size);
        else if (automatic && !next.Explore) Return();
        if (options.Sound && (!next.Sound || petChanged)) sounds.Stop();
        if (!next.Media || petChanged || next.Size != options.Size) ClearPlayer();
        bool hello = next.Sound && !options.Sound;
        options = next;
        ConfigurePlay();
        if (hello && !paused) sounds.Play(options.Pet, Act.Speak, options.Breed);
        if (studio is { IsDisposed: false }) studio.Sync(options);
        UpdateTray();
        saveAt = clock.Elapsed.TotalSeconds + .4;
        view.Invalidate();
    }

    void Save()
    {
        if (saveAt <= 0) return;
        if (!storage.Save(options))
            tray.ShowBalloonTip(4000, "Moss", "Changes are active, but Windows couldn't save your preferences.", ToolTipIcon.Warning);
        saveAt = 0;
    }

    void Toggle()
    {
        paused = !paused;
        media.SetEnabled(options.Media && !paused);
        if (paused)
        {
            sounds.Stop();
            Hide(silence: false);
        }
        UpdateTray();
        timer.Interval = paused ? 180 : 15;
    }

    void Play(Act action)
    {
        if (paused) Toggle();
        ClearPlayer();
        input.Read();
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
        follower.Play(action);
        timer.Interval = 15;
    }

    void Begin(Activity activity)
    {
        if (paused) Toggle();
        ClearPlayer();
        if (studio is { IsDisposed: false, Visible: true }) studio.WindowState = FormWindowState.Minimized;
        var sample = input.Read(); // discard the click that launched the activity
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
        timer.Interval = 15;
        if (activity == Activity.ClearHouse) Cue(SoundCue.Drop);
        if (activity is Activity.Follow or Activity.ClearHouse) return;

        var from = ground ?? pointer;
        if (activity is Activity.Yarn or Activity.Football or Activity.Bubble or Activity.Butterfly)
        {
            toys.Toss(activity, new((int)pointer.X, (int)pointer.Y), work, input.DpiScale);
            if (activity == Activity.Yarn) RefreshSurfaces(lastTick);
            return;
        }
        var surfaces = Ledges.Snapshot(work, scale);
        perch = activity == Activity.Perch ? Ledges.Find(work, from, scale, surfaces, byItself) : null;
        nextLedgeCheck = lastTick + .45;
        outing.Start(activity, from, work, scale, options.ReducedMotion, perch, options.Pet, surfaces);
    }

    void RefreshSurfaces(double now)
    {
        toys.SetSurfaces(Ledges.Snapshot(work));
        nextLedgeCheck = now + .45;
    }

    void Return(bool pack = false)
    {
        afterExit = null;
        demoAfterExit = null;
        if (outing.Active || toys.Active || follower.Playing || play.Active)
        {
            if (ground.HasValue) follower.Resume(ground.Value, scale);
            else follower.Reset();
        }
        outing.Stop(pack);
        perch = null;
        if (outing.Progress == 0 && cottage.Visible) cottage.Hide();
        toys.Hide();
        play.Reset();
        automatic = false;
        idle.Reset();
    }

    void Hide(bool silence = true)
    {
        ClearPlayer();
        if (hidden && !outing.Active && !toys.Active && !follower.Playing) return;
        hidden = true;
        Return();
        if (silence) sounds.Stop();
        view.Hide();
        cottage.Hide();
        follower.Reset();
        previous = Act.Idle;
    }

    void CheckDisplay()
    {
        float nextScale = options.Size * .01f * input.DpiScale;
        if (input.WorkArea == work && nextScale == scale) return;
        if (!work.IsEmpty) ClearPlayer();
        Return(pack: true);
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

        var sample = input.Read();
        var state = media.Current;
        SetVolume(state.Playing);
        bool overStudio = studio is { Visible: true, IsDisposed: false, ContainsFocus: true, WindowState: not FormWindowState.Minimized }
            && studio.Bounds.Contains((int)sample.Position.X, (int)sample.Position.Y);
        if (paused || !input.Available || input.WorkArea.IsEmpty || (options.HideFullscreen && input.Fullscreen)
            || (overStudio && !follower.Playing))
        {
            // A studio preview may already have queued audio this frame.
            Hide(silence: !overStudio);
            timer.Interval = paused ? 180 : 45;
            return;
        }
        if (menu.Visible) return;
        if (sample.Position != lastSample.Position)
        {
            if (now - lastMotion > 12) sounds.Prepare();
            lastMotion = now;
        }
        CheckDisplay();
        hidden = false;
        sample = play.Read(sample);
        var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
        var wasHolding = listening.Holding;
        bool direct = play.PatPressed || play.HasPriority(point) && !listening.Open;
        if (direct && wasHolding) listening.Dismiss();
        bool wasWearing = listening.Wearing;
        if (options.Media)
            listening.Update(state, sample, play.OverHeadphones(point) ? view.Headphones : Rectangle.Empty, view.Silhouette,
                player.Visible ? player.Bounds : Rectangle.Empty, input.DpiScale, now, dt, options.ReducedMotion);
        if (wasWearing != listening.Wearing) view.Invalidate();
        if (!listening.Open && player.Visible)
        {
            player.Hide();
            displayed = null;
        }
        if (wasHolding && !listening.Holding && !outing.Active && !toys.Active && !play.Active && ground.HasValue)
        {
            // Rejoining from the popup shouldn't look like a fast pointer flick.
            follower.Resume(ground.Value, scale);
            idle.Reset();
        }
        worldTime += dt * options.Tempo * .01f;
        if (!listening.Holding || ground == null) lastFrame = Advance(sample, dt, now);
        var next = lastFrame;
        if (listening.Wearing)
            next = next with { Pose = next.Pose with { Listening = true, Beat = listening.Beat } };
        ground = next.Origin;
        lastSample = sample;
        // A tap reaches from where the pet is standing. Pin the rendered paw
        // to the pointer only while a drag eases in or out, or for a toy hit.
        bool paw = next.Pose.Action is Act.Left or Act.Right or Act.Both or Act.Drag;
        view.Update(paw ? next with { Contact = follower.Grip } : next,
            paw ? follower.GripPoint : target, work, input.DpiScale, options, now, outing.Inside);
        if (outing.Progress > 0)
        {
            cottage.Show(options.Pet, new(outing.Door.X, outing.Door.Y), work, scale,
                outing.Progress, worldTime, options.ReducedMotion, outing.Inside);
        }
        else if (cottage.Visible) cottage.Hide();
        UpdateTargets();
        if (listening.Open)
        {
            player.Present(state, listening.Anchor, work, input.DpiScale);
            displayed = state;
        }
        timer.Interval = next.Pose.Action == Act.Sleep && !toys.Active && !listening.Wearing ? 45 : 15;
    }

    // Input can change between poses, and a new pose can move the hit
    // surfaces between input ticks. Keep both aligned with the visible DIB.
    void UpdateTargets()
    {
        if (cottage.Visible) cottage.PlaceBehind(view.Handle);
        bool available = listening.Wearing && (listening.Holding || lastFrame.Contact == 0);
        play.Show(view.Head, lastSample, CanPet(lastFrame), listening.Open, available ? view.Headset : default, cottage.Lip);
    }

    void ClearPlayer()
    {
        listening.Reset();
        displayed = null;
        if (player.Visible) player.Hide();
    }

    bool CanPet(FollowerFrame frame) =>
        !toys.Active && !follower.Playing && (!outing.Active || outing.Resting) &&
        frame.Contact == 0 && frame.Pose.Action is not (Act.Drag or Act.Left or Act.Right or Act.Both);

    FollowerFrame Advance(PointerSample sample, float dt, double now)
    {
        if (perch.HasValue && now >= nextLedgeCheck)
        {
            nextLedgeCheck = now + .45;
            if (!Ledges.StillValid(work, perch.Value, scale)) Return();
        }

        if (ground.HasValue && CanPet(lastFrame))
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
            idle.Interrupted(sample, input.DpiScale, dt, false, input.Typing))
        {
            // Finish stepping out, but don't toss a surprise toy over new work.
            automatic = false;
            afterExit = null;
        }
        if (outing.Active && !outing.Leaving)
        {
            var head = view.Head;
            Vector2? goal = head.IsEmpty ? null : new(head.Left + head.Width / 2f, head.Top + head.Height / 2f);
            if (idle.Interrupted(sample, input.DpiScale, dt, outing.Resting, input.Typing, goal))
            {
                if (!outing.LeaveHome()) Return();
                else idle.Reset();
            }
        }
        // Toys distinguish an approaching hand from retreat. Let a player
        // catch a surprise ball instead of cancelling it on the first motion.
        else if (automatic && toys.Active && input.Typing) Return();
        if ((!outing.Active || automatic && outing.Resting) &&
            idle.Next(sample, dt, input.DpiScale, input.Typing || toys.Active || follower.Playing,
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
            next = follower.Step(sample, options, dt, input.DpiScale);
            if (next.Pose.Action == Act.Jump && next.Pose.Lift > 0 && !options.ReducedMotion)
                next = next with { Origin = next.Origin - Vector2.UnitY * (Choreography.JumpHeight * next.Pose.Lift * scale) };
        }
        SoundFrame(next.Pose);
        target = sample.Toy && next.Pose.Action is Act.Pounce or Act.Kick ? toys.Contact : sample.Position;
        return next;
    }

    void Cue(SoundCue cue)
    {
        if (!paused && options.Sound) sounds.Play(options.Pet, cue, options.Breed);
    }

    void SoundFrame(Pose pose, bool? gestureStarted = null)
    {
        if (options.Sound)
        {
            bool stride = pose.Action is Act.Walk or Act.Run or Act.Bound;
            if (stride && pose.Travel != TravelMode.Ground)
            {
                if (pose.Action != previous || MathF.Abs(pose.Phase - lastPhase) > MathF.PI)
                    Cue(pose.Travel == TravelMode.Fly ? SoundCue.Flutter :
                        pose.Travel == TravelMode.Grip ? SoundCue.Grab : SoundCue.Step);
            }
            else if (gestureStarted ?? pose.Action != previous) sounds.Play(options.Pet, pose.Action, options.Breed);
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
            view.Presented -= UpdateTargets;
            Save();
            tray.Visible = false;
            timer.Dispose();
            studio?.Dispose();
            input.Dispose();
            player.Dispose();
            media.Dispose();
            view.Dispose();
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
