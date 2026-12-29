using System.Diagnostics;
using System.Numerics;
using Moss.Core;

namespace Moss.Windows;

// Only the globe and the sliding ceiling grip accept input. The chain,
// magnet and light spill always pass clicks through to the desktop.
internal sealed class NightLamp : Overlay
{
    readonly PlayTarget handle, mount;
    readonly PullCord cord = new();
    readonly LampArt art = new();
    readonly Overlay?[] bands = new Overlay?[LampLayout.MaxBands - 1];
    readonly Vector2[] previous = new Vector2[PullCord.Links + 1];
    Vector2 previousCenter;
    readonly Action<Graphics> draw;
    readonly Func<bool, Task<bool?>> request;
    readonly NightLightMonitor? monitor;
    Task<bool?>? pending;
    bool toggling, queued, refresh = true, dirty = true, visible, hover, gripHover, consumed;
    bool ignoreUntilUp;
    Rectangle screen, bounds;
    Vector2 anchor;
    float dpi = 1, heat, position;
    int railStart, railLength, gripOffset;
    readonly Func<double> sampleTime;
    double lastSample;
    readonly ReelFoley reel = new(), rail = new();

    public event Action? Unavailable;
    public event Action? Switched;
    public event Action<SoundCue, float>? Sound;
    public event Action<float>? PositionChanged;
    public bool? Lit { get; private set; }
    public LampLight Light { get; private set; }
    public bool Active => visible && (mount.Held || cord.Moving || heat != (Lit == true ? 1 : 0));
    internal PlayTarget Globe => handle;
    internal PlayTarget Mount => mount;
    internal bool Docked => cord.Docked;
    internal bool Tucked => cord.Tucked;
    internal bool HoldingBulb => handle.Held && cord.Held;
    public float Position
    {
        get => position;
        set
        {
            position = float.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
            if (visible && !mount.Held) Place(SavedX);
        }
    }
    int SavedX => railStart + (int)MathF.Round(position * railLength);

    public NightLamp(Func<bool, Task<bool?>>? handler = null, Func<double>? clock = null)
    {
        sampleTime = clock ?? (() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
        handle = new PlayTarget(Button, Cancel);
        mount = new PlayTarget(Grip, UndoSlide, horizontalGrip: true);
        cord.Latched += () => Sound?.Invoke(SoundCue.Latch, 0);
        draw = Paint;
        if (handler == null) monitor = new();
        request = handler ?? (toggle => Task.Run(() => NightLightBridge.Request(toggle)));
    }

    public void RefreshStatus() => refresh = true;

    void Grip(Point point, bool down)
    {
        consumed = dirty = true;
        if (down)
        {
            gripOffset = point.X - (int)anchor.X;
            rail.Reset((anchor.X - railStart) / dpi, sampleTime());
            return;
        }
        Slide(point.X);
        if (railLength <= 0 || anchor.X == SavedX) return;
        position = (anchor.X - railStart) / railLength;
        PositionChanged?.Invoke(position);
    }

    void Slide(int hand)
    {
        Place(hand - gripOffset);
        if (rail.Slide((anchor.X - railStart) / dpi, sampleTime()) is float speed)
            Sound?.Invoke(SoundCue.Rail, speed);
    }

    void UndoSlide()
    {
        ignoreUntilUp = true;
        Place(SavedX);
        consumed = dirty = true;
    }

    void Place(int x, bool displayChanged = false)
    {
        x = Math.Clamp(x, railStart, railStart + railLength);
        if (!displayChanged && x == anchor.X) return;
        float dx = (x - anchor.X) / dpi;
        anchor = new(x, screen.Top);
        cord.SetTravel((screen.Left - x) / dpi, (screen.Right - x) / dpi, screen.Height / dpi);
        if (!displayChanged) cord.SlideBase(dx);
        dirty = true;
    }

    public void Switch()
    {
        // A read may be pending when the user first pulls. Serialize all
        // writes and coalesce paired tugs during a slow driver response.
        queued = !queued;
        Pump();
    }

    void Pump()
    {
        if (pending != null)
        {
            if (!pending.IsCompleted) return;
            bool? state = pending.IsCompletedSuccessfully ? pending.Result : null;
            pending = null;
            if (toggling && !state.HasValue)
            {
                // An ambiguous write must never be retried as a toggle.
                // Check the system again before indicating success.
                refresh = true;
                queued = false;
                Lit = null;
                Unavailable?.Invoke();
            }
            // An initial status read may finish after the first tug. Don't
            // flash that pre-tug value while the actual switch is pending.
            if (state.HasValue && (toggling || !queued))
            {
                Lit = state;
                if (toggling) Switched?.Invoke();
            }
            toggling = false;
        }
        if (!queued && !refresh) return;
        toggling = queued;
        refresh = queued = false;
        pending = request(toggling);
    }

    void Button(Point point, bool down)
    {
        var hand = Local(point);
        consumed = true;
        if (down)
        {
            lastSample = sampleTime();
            cord.Take(hand);
            reel.Reset(cord.Center, lastSample);
        }
        else
        {
            // A sharp flick may begin and end between two display ticks.
            Pull(hand, release: true);
            reel.Release(cord.Center, lastSample);
            cord.Release();
        }
        dirty = true;
    }

    void Pull(Vector2 hand, bool release = false)
    {
        double time = sampleTime();
        bool toggle = cord.Drag(hand, (float)(time - lastSample), release);
        lastSample = time;
        if (reel.Pull(cord.Center, time) is float speed)
            Sound?.Invoke(speed > 0 ? SoundCue.Chain : SoundCue.Rewind, Math.Abs(speed));
        if (toggle) Switch();
    }

    void Cancel()
    {
        ignoreUntilUp = true;
        cord.Cancel();
        consumed = dirty = true;
    }

    PointerSample Consume(PointerSample sample, bool captured)
    {
        // Lost capture (including a hide mid-drag) must not let a held
        // button start a new gesture when the pet returns to the pointer.
        if ((sample.Held & Buttons.Left) == 0 || (sample.Pressed & Buttons.Left) != 0)
            ignoreUntilUp = false;
        if (!captured && !ignoreUntilUp) return sample;
        return sample with { Held = sample.Held & ~Buttons.Left, Pressed = sample.Pressed & ~Buttons.Left };
    }

    Vector2 Local(Point point) => (new Vector2(Math.Clamp(point.X, screen.Left, screen.Right - 1),
        Math.Clamp(point.Y, screen.Top, screen.Bottom - 1)) - anchor) / dpi;

    public PointerSample Update(PointerSample sample, Rectangle display, float scale,
        bool show, bool reduced, double now, float dt)
    {
        if (monitor?.NeedsRefresh(now) == true) refresh = true;
        if (show || pending != null || queued) Pump();
        if (!show || display.Width <= 0 || display.Height <= 0)
        {
            Hide();
            return Consume(sample, false);
        }

        // Finish the swing before moving to a neighbouring display. Coordinates
        // can be negative when the monitor is above/left of the primary one.
        if ((!visible || !cord.Moving && !mount.Held) && (display != screen || dpi != scale))
        {
            screen = display;
            dpi = Math.Clamp(scale, .5f, 8);
            // Save a fraction of usable travel so monitors of different
            // widths and DPIs keep both fittings on the same top edge.
            railStart = screen.Left + (int)MathF.Round((LampArt.MountWidth / 2 + 8) * dpi);
            int end = screen.Right - (int)MathF.Round((PullCord.Dock.X + LampArt.KeeperWidth / 2 + 8) * dpi);
            railLength = Math.Max(0, end - railStart);
            Place(SavedX, displayChanged: true);
        }

        var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
        bool over = handle.HitTest(point), overGrip = mount.HitTest(point);
        if (mount.Held)
        {
            Slide(point.X);
            mount.Reconcile(point, (sample.Held & Buttons.Left) != 0);
        }
        else if (handle.Held)
        {
            // Input uses real time even when the animation step is capped
            // after a slow frame or after waking the desktop.
            Pull(Local(point));
            handle.Reconcile(point, (sample.Held & Buttons.Left) != 0);
        }
        bool suppress = consumed || handle.Held || mount.Held || (over || overGrip) && (sample.Pressed & Buttons.Left) != 0;
        consumed = false;
        sample = Consume(sample, suppress);

        bool highlight = !handle.Held && !mount.Held && over;
        bool grip = mount.Held || !handle.Held && overGrip;
        float target = Lit == true ? 1 : 0;
        bool repaint = dirty || highlight != hover || grip != gripHover || target != heat || !visible;
        if (repaint || cord.Moving)
        {
            hover = highlight;
            gripHover = grip;
            if (reduced) heat = target;
            else heat += Math.Clamp(target - heat, -dt * 5, dt * 8);
            cord.Advance(dt, reduced);
            if (!cord.Held && reel.Wind(cord.Center, sampleTime()) is float speed)
                Sound?.Invoke(SoundCue.Rewind, speed);
            if (repaint || !cord.Moving || Changed()) PresentCord();
        }
        return sample;
    }

    bool Changed()
    {
        // Keep sampling a held pointer but skip subpixel rope vibrations.
        // Measure against the last paint so small movements accumulate.
        float epsilon = .125f / dpi;
        if (Vector2.DistanceSquared(previousCenter, cord.Center) > epsilon * epsilon) return true;
        for (int i = 0; i < previous.Length; ++i)
            if (Vector2.DistanceSquared(previous[i], cord.Points[i]) > epsilon * epsilon) return true;
        return false;
    }

    void PresentCord()
    {
        Span<Rectangle> regions = stackalloc Rectangle[LampLayout.MaxBands];
        int count = LampLayout.Measure(cord, heat > 0, anchor, dpi, screen, regions, art.Chain);
        if (count == 0)
        {
            Hide();
            return;
        }
        bounds = regions[0];
        PaintLayer(bounds, draw);
        for (int i = 1; i < count; ++i)
        {
            bounds = regions[i];
            (bands[i - 1] ??= new Overlay()).PaintLayer(bounds, draw);
        }
        RetireBands(count - 1);
        // Shade from the last displayed lens. A subpixel solver tick alone
        // should never force an upload of an otherwise unchanged pet.
        Light = heat > 0 ? new(anchor + dpi * cord.Lens, heat, dpi) : default;
        previousCenter = cord.Center;
        cord.Points.CopyTo(previous);
        var center = anchor + dpi * cord.Center;
        int r = Math.Max(1, (int)Math.Round((PullCord.Radius + 1) * dpi));
        handle.Show(Rectangle.Intersect(screen, new((int)Math.Round(center.X) - r,
            (int)Math.Round(center.Y) - r, 2 * r, 2 * r)));
        int half = (int)MathF.Round(LampArt.MountWidth * dpi / 2);
        mount.Show(Rectangle.Intersect(screen, new((int)anchor.X - half, screen.Top,
            2 * half, (int)MathF.Round(LampArt.MountHeight * dpi))));
        dirty = false;
        visible = true;
    }

    void Paint(Graphics g)
    {
        g.TranslateTransform(anchor.X - bounds.Left, anchor.Y - bounds.Top);
        g.ScaleTransform(dpi, dpi);
        art.Draw(g, cord, heat, hover, (bounds.Top - anchor.Y) / dpi, (bounds.Bottom - anchor.Y) / dpi, gripHover);
    }

    void RetireBands(int keep)
    {
        for (int i = keep; i < bands.Length && bands[i] != null; ++i)
        {
            bands[i]!.Dispose();
            bands[i] = null;
        }
    }

    public override void Hide()
    {
        if (!visible) return;
        mount.Hide();
        handle.Hide();
        RetireBands(0);
        base.Hide();
        Light = default;
        visible = consumed = false;
    }

    public override void Dispose()
    {
        Hide();
        mount.Dispose();
        handle.Dispose();
        art.Dispose();
        monitor?.Dispose();
        base.Dispose();
    }
}
