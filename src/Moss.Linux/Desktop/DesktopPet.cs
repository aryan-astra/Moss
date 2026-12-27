using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;

namespace Moss.Linux;

internal sealed partial class DesktopPet : IDisposable
{
    readonly PetRenderer renderer;
    readonly Action<Act> sound;
    readonly DrawHandler draw;
    readonly Follower follower = new();
    readonly Affection affection = new();
    readonly nint display, screen, root, xDisplay;
    readonly bool hasPowerManagement;
    nint window, surface, monitor;
    Preferences preferences;
    FollowerFrame previous;
    RectangleF head, bounds, localHead;
    WorkArea work;
    PointF paw;
    Point position;
    Buttons held, ignored;
    int size, density;
    float refreshIn, age;
    bool enabled, asleep, shown, dirty = true, requested;

    internal static bool Available
    {
        get
        {
            // GDK_BACKEND=x11 can still mean an Xwayland connection. Older
            // Xwayland servers may not advertise the XWAYLAND extension.
            if (!OperatingSystem.IsLinux() ||
                !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) ||
                string.Equals(Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"), "wayland",
                    StringComparison.OrdinalIgnoreCase)) return false;
            var display = gdk_display_get_default();
            if (display == 0 || gdk_display_is_closed(display) != 0 ||
                Marshal.PtrToStringUTF8(g_type_name_from_instance(display)) != "GdkX11Display" ||
                gdk_display_supports_input_shapes(display) == 0) return false;
            var screen = gdk_display_get_default_screen(display);
            return screen != 0 && gdk_screen_is_composited(screen) != 0 &&
                gdk_screen_get_rgba_visual(screen) != 0 &&
                XQueryExtension(gdk_x11_display_get_xdisplay(display), "XWAYLAND", out _, out _, out _) == 0;
        }
    }

    internal DesktopPet(PetRenderer renderer, Preferences initial, Action<Act> sound)
    {
        this.renderer = renderer;
        this.sound = sound;
        preferences = initial;
        draw = Draw;
        if (!Available) return;
        display = gdk_display_get_default();
        xDisplay = gdk_x11_display_get_xdisplay(display);
        hasPowerManagement = XQueryExtension(xDisplay, "DPMS", out _, out _, out _) != 0;
        screen = gdk_display_get_default_screen(display);
        root = gdk_screen_get_root_window(screen);

        // Override-redirect keeps the window manager from tiling or focusing
        // the sprite. Install the empty input region before the first map.
        window = gtk_window_new(1); // GTK_WINDOW_POPUP
        gtk_window_set_title(window, "Moss · Desktop pet");
        gtk_window_set_type_hint(window, 10); // GDK_WINDOW_TYPE_HINT_TOOLTIP
        gtk_window_set_accept_focus(window, 0);
        gtk_window_set_focus_on_map(window, 0);
        gtk_window_set_decorated(window, 0);
        gtk_widget_set_visual(window, gdk_screen_get_rgba_visual(screen));
        gtk_widget_set_app_paintable(window, 1);
        var empty = cairo_region_create();
        try { gtk_widget_input_shape_combine_region(window, empty); }
        finally { cairo_region_destroy(empty); }
        g_signal_connect_data(window, "draw", draw, 0, 0, 0);
    }

    internal void SetEnabled(bool enabled)
    {
        this.enabled = enabled && window != 0;
        if (!this.enabled) Hide();
        refreshIn = 0;
    }

    internal void SetPreferences(Preferences value)
    {
        if (preferences == value) return;
        if (!Roster.Current(preferences).Matches(value) || preferences.Size != value.Size)
        {
            affection.Reset();
            head = default;
        }
        preferences = value;
        dirty = true;
    }

    internal void Play(Act action)
    {
        if (!enabled) return;
        affection.Reset();
        follower.Play(action);
        requested = dirty = true;
    }

    void Hide()
    {
        if (!shown && !requested) return;
        if (shown) gtk_widget_hide(window);
        shown = requested = false;
        previous = default;
        head = default;
        held = Buttons.None;
        follower.Reset();
        affection.Reset();
    }

    internal void Tick(float dt)
    {
        if (!enabled || gdk_display_is_closed(display) != 0) return;
        dt = float.IsFinite(dt) ? Math.Clamp(dt, 0, .1f) : 0;
        refreshIn -= dt;
        bool refresh = refreshIn <= 0;
        if (refresh)
        {
            refreshIn = .5f;
            asleep = hasPowerManagement && DPMSInfo(xDisplay, out var level, out var active) != 0 &&
                active != 0 && level != 0;
        }
        if (asleep || gdk_screen_is_composited(screen) == 0)
        {
            Hide();
            return;
        }

        // The input shape stays empty, even during a pat or drag. Only the
        // pointer location and three button bits drive the reaction.
        var seat = gdk_display_get_default_seat(display);
        var device = seat == 0 ? 0 : gdk_seat_get_pointer(seat);
        if (device == 0) { Hide(); return; }
        var child = gdk_window_get_device_position(root, device, out int x, out int y, out uint mask);
        if (child != 0 && !follower.Playing)
        {
            // Leave room for the Studio's own interactive preview.
            gdk_window_get_user_data(child, out var owner);
            if (owner != 0 && owner != window) { Hide(); return; }
        }

        var current = gdk_display_get_monitor_at_point(display, x, y);
        if (current == 0) { Hide(); return; }
        if (refresh || current != monitor)
        {
            monitor = current;
            gdk_monitor_get_workarea(monitor, out work);
        }
        if (work.Width <= 0 || work.Height <= 0) { Hide(); return; }
        var buttons = ((mask & 256) != 0 ? Buttons.Left : 0) |
            ((mask & 512) != 0 ? Buttons.Middle : 0) | ((mask & 1024) != 0 ? Buttons.Right : 0);
        // A drag that started before resuming isn't a new click.
        ignored = shown ? ignored & buttons : buttons;
        buttons &= ~ignored;
        var sample = new PointerSample(new(x, y), buttons, buttons & ~held);
        held = buttons;

        // GDK reports application pixels. Device scaling enters only when
        // allocating the backing surface.
        int width = (int)MathF.Round(Math.Clamp(preferences.Size, 36, 160) * 2.2f);
        float scale = width / 220f;
        var next = Advance(sample, dt, scale);
        var pose = next.Pose;
        bool changed = pose.Action != previous.Pose.Action;
        if (preferences.Sound && (requested || (affection.Touching ? affection.Started : changed)))
            sound(pose.Action);
        previous = next;
        requested = false;

        age += dt;
        float interval = pose.Action switch
        {
            Act.Sleep => .16f,
            Act.Sit or Act.Lie when pose.Progress > .4f => .066f,
            Act.Idle when MathF.Abs(pose.Turn) < .05f && pose.TravelWeight <= .02f => .05f,
            _ => 0
        };
        int factor = gtk_widget_get_scale_factor(window);
        if (!shown || dirty || changed || age >= interval || width != size || factor != density)
        {
            if (pose.StrideDistance > 0 && !pose.ReducedMotion)
                pose = pose with { Floor = next.Origin / (scale * 2.36f) };
            Render(pose, width, factor, scale);
            age = 0;
            dirty = false;
            gtk_widget_queue_draw(window);
        }
        var point = Place(next, scale);
        if (!shown || point != position) gtk_window_move(window, point.X, point.Y);
        position = point;
        head = new(point.X + localHead.X * scale, point.Y + localHead.Y * scale,
            localHead.Width * scale, localHead.Height * scale);
        if (!shown) gtk_widget_show(window);
        shown = true;
    }

    FollowerFrame Advance(PointerSample sample, float dt, float scale)
    {
        bool resting = affection.Active;
        if (!follower.Playing && affection.TryStep(sample, head, previous, preferences, 1, dt, out var touch))
            return touch;
        if (resting) follower.Resume(previous.Origin, scale, ignoreHeld: sample.Pressed == Buttons.None);
        var frame = follower.Step(sample, preferences, dt);
        if (frame.Pose is { Action: Act.Jump, ReducedMotion: false } jump)
            frame = frame with { Origin = frame.Origin - Vector2.UnitY * (Choreography.JumpHeight * scale * jump.Lift) };
        return frame;
    }

    Point Place(FollowerFrame frame, float scale)
    {
        var start = frame.Origin - new Vector2(110, 145) * scale;
        bool reaching = frame.Pose.Action is Act.Left or Act.Right or Act.Both or Act.Drag;
        if (reaching && !frame.Pose.ReducedMotion)
            start += Reach(frame) * scale;
        // Leave the clear margins outside the work area at an edge. During
        // a drag the paw follows the grip.
        float left = work.X - (bounds.Left - 4) * scale;
        float top = work.Y - (bounds.Top - 4) * scale;
        float right = work.X + work.Width - (bounds.Right + 4) * scale;
        float bottom = work.Y + work.Height - (bounds.Bottom + 4) * scale;
        start.X = Math.Clamp(start.X, left, Math.Max(left, right));
        start.Y = Math.Clamp(start.Y, top, Math.Max(top, bottom));
        if (reaching)
            start = Vector2.Lerp(start, follower.GripPoint - new Vector2(paw.X, paw.Y) * scale, follower.Grip);
        return new((int)MathF.Round(start.X), (int)MathF.Round(start.Y));
    }

    // The Windows companion takes a short step so an extended paw can
    // reach across the pointer gap. Keep the same timing and reach limits.
    Vector2 Reach(FollowerFrame frame)
    {
        var pose = frame.Pose;
        var aim = new Vector2(pose.AimX, pose.AimY) * 2.36f;
        float distance = aim.Length();
        if (distance <= 1 || distance >= 162) return default;
        float u = pose.Progress;
        float weight = pose.Action == Act.Drag ? Ease(u) :
            Ease((u - .08f) / .31f) * Ease((.96f - u) / .42f);
        var offset = new Vector2(110 - paw.X, 105 - paw.Y) + aim * Math.Max(0, 1 - 5 / distance);
        float limit = Math.Min(1, 66 / Math.Max(1, offset.Length()));
        return offset * (weight * Ease((162 - distance) / 52) * limit * frame.StepScale);

        static float Ease(float value)
        {
            float t = Math.Clamp(value, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }

    void Render(Pose pose, int width, int factor, float scale)
    {
        if (size != width || density != factor)
        {
            size = width;
            density = factor;
            if (surface != 0) cairo_surface_destroy(surface);
            surface = cairo_image_surface_create(0, size * factor, size * factor); // ARGB32
            cairo_surface_set_device_scale(surface, factor, factor);
            gtk_window_resize(window, size, size);
        }
        var cr = cairo_create(surface);
        try
        {
            cairo_set_operator(cr, 0); // CLEAR
            cairo_paint(cr);
            cairo_set_operator(cr, 2); // OVER
            renderer.Draw(cr, preferences, pose, size / 2d, size / 2d, scale);
            // Cache with this surface before a Studio draw reuses the renderer.
            bounds = renderer.Bounds;
            localHead = renderer.HeadBounds;
            paw = renderer.Contact;
        }
        finally { cairo_destroy(cr); }
    }

    int Draw(nint widget, nint cr, nint data)
    {
        Guard.Run(() =>
        {
            if (surface == 0) return;
            cairo_set_operator(cr, 1); // SOURCE replaces transparent pixels too
            cairo_set_source_surface(cr, surface, 0, 0);
            cairo_paint(cr);
        });
        return 1;
    }

    public void Dispose()
    {
        enabled = shown = false;
        if (window != 0) gtk_widget_destroy(window);
        if (surface != 0) cairo_surface_destroy(surface);
        surface = window = 0;
        GC.KeepAlive(draw);
    }
}
