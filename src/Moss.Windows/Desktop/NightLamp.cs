using System.Numerics;
using Moss.Core;

namespace Moss.Windows;

// The art (including the halo and the entire cable) passes mouse input
// through. A second, non-activating surface catches only the glass globe.
internal sealed class NightLamp : Overlay
{
    readonly PlayTarget handle;
    readonly PullCord cord = new();
    readonly LampArt art = new();
    readonly Action<Graphics> draw;
    readonly Func<bool, Task<bool?>> request;
    readonly NightLightMonitor? monitor;
    Task<bool?>? pending;
    bool toggling, queued, refresh = true, dirty = true, visible, hover, consumed;
    Rectangle screen, bounds;
    Vector2 anchor;
    float dpi = 1, heat;

    public event Action? Unavailable;
    public event Action? Switched;
    public bool? Lit { get; private set; }
    public bool Active => visible && (cord.Moving || heat != (Lit == true ? 1 : 0));
    internal PlayTarget Globe => handle;
    internal bool Docked => cord.Docked;

    public NightLamp(Func<bool, Task<bool?>>? handler = null)
    {
        handle = new PlayTarget(Button, Cancel);
        draw = Paint;
        if (handler == null) monitor = new();
        request = handler ?? (toggle => Task.Run(() => NightLightBridge.Request(toggle)));
    }

    public void RefreshStatus() => refresh = true;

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
                Unavailable?.Invoke();
            }
            if (state.HasValue)
            {
                Lit = state;
                if (!state.Value && !queued) cord.Park();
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
        if (down) cord.Take(hand);
        else
        {
            if (cord.Drag(hand, 0)) Switch();
            cord.Release((Lit == true) ^ toggling ^ queued);
        }
        dirty = true;
    }

    void Cancel()
    {
        cord.Cancel();
        consumed = dirty = true;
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
            return sample;
        }

        // Don't jump to a neighbouring screen mid-grab. Screen coordinates
        // can be negative when the monitor is above/left of the primary one.
        if (!handle.Held && (display != screen || dpi != scale))
        {
            screen = display;
            dpi = Math.Clamp(scale, .5f, 8);
            float offset = Math.Min(screen.Width * .62f, Math.Max(256 * dpi, screen.Width * .19f));
            anchor = new(screen.Right - MathF.Round(offset), screen.Top);
            dirty = true;
        }

        var point = new Point((int)sample.Position.X, (int)sample.Position.Y);
        bool over = handle.HitTest(point);
        if (handle.Held)
        {
            if (cord.Drag(Local(point), dt)) Switch();
            handle.Reconcile(point, (sample.Held & Buttons.Left) != 0);
        }
        bool suppress = consumed || handle.Held || over && (sample.Pressed & Buttons.Left) != 0;
        consumed = false;
        if (suppress)
            sample = sample with { Held = sample.Held & ~Buttons.Left, Pressed = sample.Pressed & ~Buttons.Left };

        bool highlight = !handle.Held && over;
        float target = Lit == true ? 1 : 0;
        if (dirty || highlight != hover || cord.Moving || target != heat || !visible)
        {
            hover = highlight;
            if (reduced) heat = target;
            else heat += Math.Clamp(target - heat, -dt * 5, dt * 8);
            cord.Advance(dt, reduced);
            PresentCord();
        }
        return sample;
    }

    void PresentCord()
    {
        float extent = heat > 0 ? LampArt.Extent : 34;
        Vector2 lo = Vector2.Min(new(-9, 0), cord.Center - new Vector2(extent));
        Vector2 hi = Vector2.Max(new(PullCord.Dock.X + 21, 9), cord.Center + new Vector2(extent));
        foreach (var point in cord.Points)
        {
            lo = Vector2.Min(lo, point - new Vector2(5));
            hi = Vector2.Max(hi, point + new Vector2(5));
        }
        var start = anchor + lo * dpi;
        var end = anchor + hi * dpi;
        bounds = Rectangle.Intersect(screen, Rectangle.FromLTRB((int)MathF.Floor(start.X),
            (int)MathF.Floor(start.Y), (int)MathF.Ceiling(end.X), (int)MathF.Ceiling(end.Y)));
        if (bounds.IsEmpty)
        {
            Hide();
            return;
        }
        PaintLayer(bounds, draw);
        var center = anchor + dpi * cord.Center;
        int r = Math.Max(1, (int)Math.Round(15 * dpi));
        handle.Show(Rectangle.Intersect(screen, new((int)Math.Round(center.X) - r,
            (int)Math.Round(center.Y) - r, 2 * r, 2 * r)));
        dirty = false;
        visible = true;
    }

    void Paint(Graphics g)
    {
        g.TranslateTransform(anchor.X - bounds.Left, anchor.Y - bounds.Top);
        g.ScaleTransform(dpi, dpi);
        art.Draw(g, cord, heat, hover);
    }

    public override void Hide()
    {
        if (!visible) return;
        handle.Hide();
        base.Hide();
        visible = consumed = false;
    }

    public override void Dispose()
    {
        Hide();
        handle.Dispose();
        art.Dispose();
        monitor?.Dispose();
        base.Dispose();
    }
}
