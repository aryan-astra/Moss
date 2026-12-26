using System.Diagnostics;
using Moss.Core;

namespace Moss.Windows;

internal sealed class CompanionApp : ApplicationContext
{
    private readonly DesktopInput input = new();
    private readonly CompanionView view = new();
    private readonly Follower follower = new();
    private readonly Yarn yarn = new();
    private readonly PetSounds sounds = new();
    private readonly PreferenceStore storage = new();
    private readonly EventWaitHandle signal;
    private readonly NotifyIcon tray = new();
    private readonly Icon icon = Program.LoadIcon();
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem pause = new();
    private readonly ToolStripMenuItem toy = new();
    private readonly ToolStripMenuItem choose = new("Companion");
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private StudioForm? studio;
    private Preferences options;
    private bool paused, hidden;
    private double lastTick, demoUntil, saveAt;
    private Act previous;

    public CompanionApp(EventWaitHandle signal)
    {
        this.signal = signal;
        options = storage.Load();
        menu.Items.Add("Open studio…", null, (_, _) => OpenStudio());
        foreach (var pet in Enum.GetValues<Species>())
            choose.DropDownItems.Add($"{Roster.Name(pet)}  ·  {Roster.Kind(pet)}", null,
                (_, _) => Change(options with { Pet = pet }));
        menu.Items.Add(choose);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(toy);
        toy.Click += (_, _) =>
        {
            if (yarn.Active) yarn.Hide();
            else
            {
                if (paused) Toggle();
                yarn.Toss(Cursor.Position, input.WorkArea, input.DpiScale);
            }
        };
        menu.Items.Add("Dance", null, (_, _) => Play(Act.Dance));
        menu.Items.Add("Say hello", null, (_, _) => Play(Act.Speak));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(pause);
        if (input.HotkeyRegistered) pause.ShortcutKeyDisplayString = "Ctrl+Alt+Shift+M";
        pause.Click += (_, _) => Toggle();
        menu.Items.Add("Exit Moss", null, (_, _) => ExitThread());
        menu.Opening += (_, _) =>
        {
            toy.Text = yarn.Active ? "Put yarn away" : "Toss yarn";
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

    void UpdateTray() => tray.Text = paused ? "Moss is paused" : $"Moss  ·  {Roster.Name(options.Pet)}  ·  Click to customize";

    public void OpenStudio()
    {
        if (studio == null || studio.IsDisposed)
            studio = new StudioForm(options, Change, Play);
        studio.Show();
        studio.WindowState = FormWindowState.Normal;
        studio.Activate();
    }

    void Change(Preferences next)
    {
        if (!next.Sound) sounds.Stop();
        options = next;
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
        yarn.Hide();
        // A real button press over the studio must not replace the demonstration.
        input.Read();
        follower.Play(action);
        demoUntil = clock.Elapsed.TotalSeconds + Choreography.Duration(action);
        timer.Interval = 15;
    }

    void Hide()
    {
        if (!hidden)
        {
            hidden = true;
            sounds.Stop();
            view.Hide();
            follower.Reset();
            previous = Act.Idle;
        }
        if (!menu.Visible) yarn.Hide();
    }

    void Tick(object? sender, EventArgs args)
    {
        double now = clock.Elapsed.TotalSeconds;
        float dt = (float)Math.Min(.1, now - lastTick);
        lastTick = now;
        if (saveAt > 0 && now >= saveAt) Save();
        if (signal.WaitOne(0)) OpenStudio();

        var sample = input.Read();
        bool demo = now < demoUntil;
        // A studio behind another app must not leave a pet-free rectangle
        // on the desktop. Only suppress the overlay while using our controls.
        bool overStudio = studio is { Visible: true, IsDisposed: false, ContainsFocus: true, WindowState: not FormWindowState.Minimized }
            && studio.Bounds.Contains((int)sample.Position.X, (int)sample.Position.Y);
        if (paused || !input.Available || input.WorkArea.IsEmpty || (options.HideFullscreen && input.Fullscreen)
            || menu.Visible || (overStudio && !demo))
        {
            Hide();
            timer.Interval = paused ? 180 : 45;
            return;
        }
        hidden = false;
        if (demo) sample = new(sample.Position);
        if (yarn.Active) sample = yarn.Update(sample, dt, input.WorkArea, input.DpiScale);
        var next = follower.Step(sample, options, dt, input.DpiScale);
        var act = next.Pose.Action;
        if (act != previous && options.Sound && (!options.FadeTyping || !input.Typing))
            sounds.Play(options.Pet, act);
        previous = act;
        byte opacity = options.FadeTyping && input.Typing && !demo ? (byte)65 : (byte)255;
        view.Update(next, sample.Position, input.WorkArea, input.DpiScale, opacity, options, now);
        timer.Interval = act == Act.Sleep && !yarn.Active ? 45 : 15;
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
            yarn.Dispose();
            tray.Dispose();
            menu.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
