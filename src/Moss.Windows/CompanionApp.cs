using System.Diagnostics;
using System.Numerics;
using Moss.Core;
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
    private readonly PetSounds sounds = new();
    private readonly PreferenceStore storage = new();
    private readonly EventWaitHandle signal;
    private readonly NotifyIcon tray = new();
    private readonly Icon icon = Program.LoadIcon();
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem pause = new();
    private readonly ToolStripMenuItem choose = new("Companion");
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private StudioForm? studio;
    private Preferences options;
    private bool paused, hidden, automatic;
    private double lastTick, saveAt;
    private float worldTime, lastPhase, scale;
    private Rectangle work;
    private Vector2? ground;
    private Act previous;
    private readonly AdventureClock idle = new();

    public CompanionApp(EventWaitHandle signal)
    {
        this.signal = signal;
        options = storage.Load();
        ConfigurePlay();
        toys.React += follower.Play;
        toys.Sound += Cue;
        outing.Sound += Cue;
        menu.Items.Add("Open studio…", null, (_, _) => OpenStudio());
        foreach (var pet in Enum.GetValues<Species>())
            choose.DropDownItems.Add($"{Roster.Name(pet)}  ·  {Roster.Kind(pet)}", null,
                (_, _) => Change(options with { Pet = pet }));
        menu.Items.Add(choose);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Follow pointer", null, (_, _) => Begin(Activity.Follow));
        AddGroup("Toys", Activity.Yarn, Activity.Football, Activity.Bubble, Activity.Butterfly);
        AddGroup("Explore", Activity.Roam, Activity.Perch, Activity.TopLeft, Activity.TopRight,
            Activity.BottomLeft, Activity.BottomRight);
        AddGroup("Cottage", Activity.Build, Activity.Home, Activity.ClearHouse);
        menu.Items.Add("Dance", null, (_, _) => Play(Act.Dance));
        menu.Items.Add("Say hello", null, (_, _) => Play(Act.Speak));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(pause);
        if (input.HotkeyRegistered) pause.ShortcutKeyDisplayString = "Ctrl+Alt+Shift+M";
        pause.Click += (_, _) => Toggle();
        menu.Items.Add("Exit Moss", null, (_, _) => ExitThread());
        menu.Opening += (_, _) =>
        {
            pause.Text = paused ? "Resume" : "Pause";
            foreach (ToolStripMenuItem item in choose.DropDownItems)
                item.Checked = item == choose.DropDownItems[(int)options.Pet];
        };
        tray.ContextMenuStrip = menu;
        tray.Icon = icon;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) OpenStudio(); };
        UpdateTray();
        tray.Visible = true;
        input.ToggleRequested += Toggle;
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

    void UpdateTray() => tray.Text = paused ? "Moss is paused" : $"Moss  ·  {Roster.Name(options.Pet)}  ·  Click to customize";

    public void OpenStudio()
    {
        if (studio == null || studio.IsDisposed)
            studio = new StudioForm(options, Change, Play, Begin);
        studio.Show();
        studio.WindowState = FormWindowState.Normal;
        studio.Activate();
    }

    void ConfigurePlay()
    {
        sounds.Volume = options.Volume;
        toys.Tempo = options.Tempo;
        toys.ReducedMotion = options.ReducedMotion;
        toys.Effects = options.Effects;
    }

    void Change(Preferences next)
    {
        if (options.Pet != next.Pet || options.Size != next.Size || options.ReducedMotion != next.ReducedMotion)
            Return(pack: options.Pet != next.Pet || options.Size != next.Size);
        else if (automatic && !next.Explore) Return();
        if (options.Sound && (!next.Sound || options.Pet != next.Pet)) sounds.Stop();
        bool hello = next.Sound && !options.Sound;
        options = next;
        ConfigurePlay();
        if (hello) sounds.Play(options.Pet, Act.Speak);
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
        if (paused) Hide();
        UpdateTray();
        timer.Interval = paused ? 180 : 15;
    }

    void Play(Act action)
    {
        if (paused) Toggle();
        input.Read();
        if (!input.Available || input.WorkArea.IsEmpty) return;
        CheckDisplay();
        Return();
        follower.Play(action);
        timer.Interval = 15;
    }

    void Begin(Activity activity)
    {
        if (paused) Toggle();
        if (studio is { IsDisposed: false, Visible: true }) studio.WindowState = FormWindowState.Minimized;
        var sample = input.Read(); // discard the click that launched the activity
        if (!input.Available || input.WorkArea.IsEmpty) return;
        CheckDisplay();
        Begin(activity, sample.Position, false);
    }

    void Begin(Activity activity, Vector2 pointer, bool byItself)
    {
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
            return;
        }
        var ledge = activity == Activity.Perch ? Ledges.Find(work, from, scale) : null;
        outing.Start(activity, from, work, scale, options.ReducedMotion, ledge);
    }

    void Return(bool pack = false)
    {
        if (outing.Active || toys.Active || follower.Playing)
        {
            if (ground.HasValue) follower.Resume(ground.Value, scale);
            else follower.Reset();
        }
        outing.Stop(pack);
        if (outing.Progress == 0 && cottage.Visible) cottage.Hide();
        toys.Hide();
        automatic = false;
        idle.Reset();
    }

    void Hide()
    {
        if (hidden && !outing.Active && !toys.Active && !follower.Playing) return;
        hidden = true;
        Return();
        sounds.Stop();
        view.Hide();
        cottage.Hide();
        follower.Reset();
        previous = Act.Idle;
    }

    void CheckDisplay()
    {
        float nextScale = options.Size * .01f * input.DpiScale;
        if (input.WorkArea == work && nextScale == scale) return;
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
        bool overStudio = studio is { Visible: true, IsDisposed: false, ContainsFocus: true, WindowState: not FormWindowState.Minimized }
            && studio.Bounds.Contains((int)sample.Position.X, (int)sample.Position.Y);
        if (paused || !input.Available || input.WorkArea.IsEmpty || (options.HideFullscreen && input.Fullscreen)
            || (overStudio && !follower.Playing))
        {
            Hide();
            timer.Interval = paused ? 180 : 45;
            return;
        }
        if (menu.Visible) return;
        CheckDisplay();
        hidden = false;
        float elapsed = dt * options.Tempo * .01f;
        worldTime += elapsed;

        if (outing.Active || (automatic && toys.Active))
        {
            if (idle.Interrupted(sample, input.DpiScale, dt, outing.Resting, input.Typing)) Return();
        }
        else if (idle.Next(sample, dt, input.DpiScale, input.Typing || toys.Active || follower.Playing,
            options, outing.Progress == 1) is Activity activity)
            Begin(activity, sample.Position, true);

        FollowerFrame next;
        if (outing.Active)
        {
            next = outing.Step(elapsed);
            if (!outing.Active)
            {
                follower.Resume(next.Origin, scale);
                idle.Reset();
                automatic = false;
            }
        }
        else
        {
            if (toys.Active)
            {
                sample = toys.Update(sample, dt, work, input.DpiScale, ground ?? sample.Position, scale);
                if (!toys.Active)
                {
                    idle.Reset();
                    automatic = false;
                }
            }
            next = follower.Step(sample, options, dt, input.DpiScale);
            if (next.Pose.Lift > 0 && !options.ReducedMotion)
                next = next with { Origin = next.Origin - Vector2.UnitY * (28 * next.Pose.Lift * scale) };
        }
        ground = next.Origin;
        SoundFrame(next.Pose);
        var target = sample.Toy && next.Pose.Action is Act.Pounce or Act.Kick ? toys.Contact : sample.Position;
        view.Update(next, target, work, input.DpiScale, options, now);
        if (outing.Progress > 0)
        {
            cottage.Show(options.Pet, new(outing.Door.X, outing.Door.Y), work, scale,
                outing.Progress, worldTime, options.ReducedMotion);
            cottage.PlaceBehind(view.Handle);
        }
        else if (cottage.Visible) cottage.Hide();
        timer.Interval = next.Pose.Action == Act.Sleep && !toys.Active ? 45 : 15;
    }

    void Cue(SoundCue cue)
    {
        if (options.Sound) sounds.Play(options.Pet, cue);
    }

    void SoundFrame(Pose pose)
    {
        if (options.Sound)
        {
            if (pose.Action != previous) sounds.Play(options.Pet, pose.Action);
            else if (pose.Action is Act.Walk or Act.Run or Act.Bound && pose.Phase < lastPhase)
                Cue(SoundCue.Step);
        }
        previous = pose.Action;
        lastPhase = pose.Phase;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            Save();
            tray.Visible = false;
            timer.Dispose();
            studio?.Dispose();
            input.Dispose();
            view.Dispose();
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
