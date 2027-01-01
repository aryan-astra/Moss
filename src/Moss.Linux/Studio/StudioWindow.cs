using Moss.Core;

namespace Moss.Linux;

internal sealed partial class StudioWindow : IDisposable
{
    private readonly PetRenderer renderer;
    private readonly Action<Preferences> changed;
    private readonly Action<Act> play, sound;
    private readonly Action quit;
    private readonly nint layout, pages, groups, desktop, close, status, meadow, name, description, tricks;
    private readonly nint title, controls, panel, back;
    private readonly bool desktopAvailable;
    private bool mini, wasMaximized;
    private int studioWidth, studioHeight;
    private Preferences preferences;
    private bool initialized, onDesktop, stacked, updating, disposed;

    internal nint Handle { get; }
    internal bool MinimizeOnClose { get; set; }
    internal const int PageCount = 5;
    internal bool Visible => !disposed && N.gtk_widget_get_mapped(Handle) != 0 &&
        (N.gdk_window_get_state(N.gtk_widget_get_window(Handle)) & (1u << 1)) == 0; // GDK_WINDOW_STATE_ICONIFIED

    internal StudioWindow(PetRenderer renderer, Preferences initial, bool desktopAvailable,
        Action<Preferences> changed, Action<Act> play, Action<Act> sound, Action<bool> setDesktop, Action quit,
        PrivacySettings privacy, ContactClient contact)
    {
        this.renderer = renderer;
        this.desktopAvailable = desktopAvailable;
        this.changed = changed;
        this.play = play;
        this.sound = sound;
        this.quit = quit;
        preferences = initial;

        Handle = N.gtk_window_new(0);
        N.gtk_window_set_title(Handle, "Moss · Companion Studio");
        N.gtk_window_set_icon_name(Handle, "moss");
        var (width, height) = InitialSize();
        N.gtk_window_set_default_size(Handle, width, height);
        stacked = width < StackBelow;
        N.gtk_widget_set_name(Handle, "moss-studio");
        ApplyTheme();
        Event(Handle, "delete-event", _ => { Close(); return true; });
        Event(Handle, "key-press-event", Shortcuts);

        // A single viewport keeps every control reachable on small displays and
        // with large system fonts. GTK handles focus scrolling and device scale.
        var scroll = N.gtk_scrolled_window_new(0, 0);
        N.gtk_container_add(Handle, scroll);
        layout = Box(vertical: stacked);
        N.gtk_container_add(scroll, layout);

        var preview = Pack(layout, Box(vertical: true, style: "preview"), expand: true);
        title = Pack(preview, Box(vertical: true, spacing: 3, style: "sky"));
        name = Pack(title, Label("", "name", centered: true));
        description = Pack(title, Label("", centered: true));
        meadow = Pack(preview, N.gtk_drawing_area_new(), expand: true);
        AttachMeadow();

        controls = Pack(preview, Box(vertical: true, spacing: 12, padding: 18));
        Pack(controls, Label("Tap to paw   ·   Hold to reach   ·   Drag to turn", "hint", centered: true));
        var actions = Pack(controls, Box(vertical: false, spacing: 8));
        tricks = Pack(actions, Combo("Preview action", Enum.GetValues<Act>().Select(ActionName)), expand: true);
        N.gtk_combo_box_set_active(tricks, (int)Act.Idle);
        Signal(tricks, "changed", () => Preview((Act)N.gtk_combo_box_get_active(tricks)));
        Pack(actions, Button("Replay", () => Preview(action), "primary"));
        var gestures = Pack(controls, Box(vertical: false, spacing: 8));
        Pack(gestures, Button("Wave", () => Preview(Act.Wave)), expand: true);
        Pack(gestures, Button("Pat", () => Preview(Act.Pat)), expand: true);
        Pack(gestures, Button("Dizzy", () => Preview(Act.Dizzy)), expand: true);
        Pack(controls, Label("Rub the head or wiggle over the cheeks.", "hint", centered: true));

        back = Pack(preview, Button("Back to Studio", () => SetMini(false)));
        panel = Pack(layout, Box(vertical: true, spacing: 16, padding: 22), expand: true);
        var header = Pack(panel, Box(vertical: false, spacing: 10));
        Pack(header, Label("Moss Studio", "brand"), expand: true);
        Pack(header, Button("Mini view", () => SetMini(true)));
        desktop = Pack(header, N.gtk_check_button_new_with_label("Desktop pet"));
        Signal(desktop, "toggled", () => setDesktop(Checked(desktop)));
        N.gtk_widget_set_sensitive(desktop, desktopAvailable ? 1 : 0);

        pages = N.gtk_stack_new();
        N.gtk_stack_set_vhomogeneous(pages, 0);
        groups = N.gtk_stack_new();
        Pack(panel, Switcher(pages, "sections"));
        Pack(panel, pages, expand: true);
        N.gtk_stack_add_titled(pages, Companions(), "0", "Companions");
        N.gtk_stack_add_titled(pages, Looks(), "1", "Looks");
        N.gtk_stack_add_titled(pages, Settings(), "2", "Settings");
        N.gtk_stack_add_titled(pages, Contact(contact), "3", "Contact");
        N.gtk_stack_add_titled(pages, Privacy(privacy), "4", "Privacy");

        var footer = Pack(panel, Box(vertical: false, spacing: 10, style: "footer"));
        status = Pack(footer, Label("", "muted"), expand: true);
        N.gtk_label_set_line_wrap(status, 1);
        N.gtk_label_set_max_width_chars(status, 30);
        close = Pack(footer, Button("Close to desktop", Close, "primary"));
        Pack(footer, Button("Quit", quit));
        // Make the stack pages selectable without presenting the top level.
        N.gtk_widget_show_all(scroll);
        N.gtk_widget_hide(back);
        SetDesktop(false);
        SetPreferences(initial);
    }

    private const int StackBelow = 780;

    private static (int Width, int Height) InitialSize()
    {
        var display = N.gdk_display_get_default();
        var monitor = N.gdk_display_get_primary_monitor(display);
        if (monitor == 0) monitor = N.gdk_display_get_monitor(display, 0);
        if (monitor == 0) return (940, 670);
        N.gdk_monitor_get_workarea(monitor, out var work);
        // Both APIs work in logical pixels, including on a scaled monitor.
        return (Math.Clamp(work.Width - 24, 1, 940), Math.Clamp(work.Height - 80, 1, 670));
    }

    internal void Show()
    {
        SetMini(false);
        lastTick = null;
        N.gtk_window_present(Handle);
    }

    // A regular, resizable meadow works even when the compositor keeps
    // the global pointer private. Stacking above other windows is a hint.
    internal void SetMini(bool enabled)
    {
        if (mini == enabled) return;
        ResetTouch();
        if (enabled)
        {
            N.gtk_window_get_size(Handle, out studioWidth, out studioHeight);
            wasMaximized = N.gtk_window_is_maximized(Handle) != 0;
            if (wasMaximized) N.gtk_window_unmaximize(Handle);
        }
        mini = enabled;
        N.gtk_widget_set_visible(title, mini ? 0 : 1);
        N.gtk_widget_set_visible(controls, mini ? 0 : 1);
        N.gtk_widget_set_visible(panel, mini ? 0 : 1);
        N.gtk_widget_set_visible(back, mini ? 1 : 0);
        N.gtk_window_set_keep_above(Handle, mini ? 1 : 0);
        N.gtk_window_resize(Handle, mini ? 320 : studioWidth, mini ? 300 : studioHeight);
        if (!mini && wasMaximized) N.gtk_window_maximize(Handle);
        N.gtk_widget_grab_focus(meadow);
    }

    private void Close()
    {
        if (!onDesktop) quit();
        else
        {
            ResetTouch();
            if (MinimizeOnClose) Native.gtk_window_iconify(Handle);
            else N.gtk_widget_hide(Handle);
        }
    }

    internal void SetDesktop(bool enabled)
    {
        onDesktop = desktopAvailable && enabled;
        Sync(() => N.gtk_toggle_button_set_active(desktop, onDesktop ? 1 : 0));
        N.gtk_widget_set_visible(close, onDesktop ? 1 : 0);
        N.gtk_label_set_text(status, onDesktop ?
            (MinimizeOnClose ? "Restore the window to reopen Studio." : "Launch Moss again to reopen Studio.") :
            desktopAvailable ? "Playing in the meadow." : "Use Mini view to keep your pet nearby.");
    }

    internal void SetPreferences(Preferences value)
    {
        bool different = !Roster.Current(preferences).Matches(value);
        if (different || preferences.ReducedMotion != value.ReducedMotion) ResetTouch();
        if (different) heading = InitialHeading;
        if (preferences.Anime != value.Anime) N.gtk_widget_queue_draw(groups);
        preferences = value;
        var pet = Roster.Current(value);
        N.gtk_label_set_text(name, pet.Name);
        N.gtk_label_set_text(description, $"{pet.Kind}   ·   {pet.Trait}");
        if (different || !initialized)
            N.gtk_stack_set_visible_child_name(groups, pet.Group.ToString());
        initialized = true;
        Sync(() =>
        {
            foreach (var bind in bindings) bind(value);
        });
        RefreshPreview();
    }

    private void Apply(Preferences value)
    {
        if (value == preferences) return;
        SetPreferences(value);
        changed(value);
    }

    internal void SelectPage(int index)
    {
        SetMini(false);
        N.gtk_stack_set_visible_child_name(pages, index.ToString());
    }

    private bool Shortcuts(nint e)
    {
        if (N.gdk_event_get_state(e, out uint modifiers) == 0 || (modifiers & 4) == 0 ||
            N.gdk_event_get_keyval(e, out uint key) == 0) return false;
        if (key is >= '1' and < '1' + PageCount) SelectPage((int)key - '1');
        else if (key is 0xff09 or 0xfe20) // Tab / ISO_Left_Tab
        {
            int current = System.Runtime.InteropServices.Marshal.ReadByte(N.gtk_stack_get_visible_child_name(pages)) - '0';
            SelectPage((current + ((modifiers & 1) == 0 ? 1 : PageCount - 1)) % PageCount);
        }
        else if (key == 'm') SetMini(!mini);
        else if (key == 'w') Close();
        else if (key == 'q') quit();
        else return false;
        return true;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        CancelContact();
        N.gtk_widget_destroy(Handle);
        N.gtk_style_context_remove_provider_for_screen(screen, provider);
        N.g_object_unref(provider);
        backdrop.Dispose();
        callbacks.Clear();
    }
}
