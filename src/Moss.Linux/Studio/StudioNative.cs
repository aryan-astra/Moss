using System.Runtime.InteropServices;

namespace Moss.Linux;

internal sealed partial class StudioWindow
{
    // Native signal closures hold raw code pointers. Keep their delegates
    // alive until the toplevel and all its children have been destroyed.
    private readonly List<Delegate> callbacks = [];
    private delegate void Notification(nint sender, nint data);
    private delegate int WidgetEvent(nint sender, nint argument, nint data);

    private void Connect(nint widget, string signal, Delegate callback)
    {
        callbacks.Add(callback);
        N.g_signal_connect_data(widget, signal, Marshal.GetFunctionPointerForDelegate(callback), 0, 0, 0);
    }

    private void Signal(nint widget, string signal, Action callback) =>
        Connect(widget, signal, (Notification)((_, _) =>
        {
            if (!updating && !disposed) Guard.Run(callback);
        }));

    private void Event(nint widget, string signal, Func<nint, bool> callback) =>
        Connect(widget, signal, (WidgetEvent)((_, argument, _) =>
        {
            bool handled = false;
            if (!disposed) Guard.Run(() => handled = callback(argument));
            return handled ? 1 : 0;
        }));

    private void Sync(Action update)
    {
        bool wasUpdating = updating;
        updating = true;
        try { update(); }
        finally { updating = wasUpdating; }
    }

    private static partial class N
    {
        private const string Gtk = "libgtk-3.so.0", Gdk = "libgdk-3.so.0",
            GObject = "libgobject-2.0.so.0", Atk = "libatk-1.0.so.0";

        [StructLayout(LayoutKind.Sequential)]
        internal struct Rgba { internal double Red, Green, Blue, Alpha; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Rectangle { internal int X, Y, Width, Height; }

        [DllImport(Gtk)] internal static extern nint gtk_window_new(int type);
        [DllImport(Gtk)] internal static extern void gtk_window_set_title(nint window, string title);
        [DllImport(Gtk)] internal static extern void gtk_window_set_icon_name(nint window, string name);
        [DllImport(Gtk)] internal static extern void gtk_window_set_default_size(nint window, int width, int height);
        [DllImport(Gtk)] internal static extern void gtk_window_present(nint window);
        [DllImport(Gtk)] internal static extern void gtk_window_get_size(nint window, out int width, out int height);
        [DllImport(Gtk)] internal static extern void gtk_window_resize(nint window, int width, int height);
        [DllImport(Gtk)] internal static extern int gtk_window_is_maximized(nint window);
        [DllImport(Gtk)] internal static extern void gtk_window_maximize(nint window);
        [DllImport(Gtk)] internal static extern void gtk_window_unmaximize(nint window);
        [DllImport(Gtk)] internal static extern void gtk_window_set_keep_above(nint window, int setting);
        [DllImport(Gtk)] internal static extern void gtk_widget_set_name(nint widget, string name);
        [DllImport(Gtk)] internal static extern void gtk_widget_set_size_request(nint widget, int width, int height);
        [DllImport(Gtk)] internal static extern int gtk_widget_get_allocated_width(nint widget);
        [DllImport(Gtk)] internal static extern int gtk_widget_get_allocated_height(nint widget);
        [DllImport(Gtk)] internal static extern int gtk_widget_get_scale_factor(nint widget);
        [DllImport(Gtk)] internal static extern int gtk_widget_get_mapped(nint widget);
        [DllImport(Gtk)] internal static extern nint gtk_widget_get_window(nint widget);
        [DllImport(Gdk)] internal static extern uint gdk_window_get_state(nint window);
        [DllImport(Gtk)] internal static extern void gtk_widget_set_visible(nint widget, int visible);
        [DllImport(Gtk)] internal static extern void gtk_widget_set_sensitive(nint widget, int enabled);
        [DllImport(Gtk)] internal static extern void gtk_widget_show_all(nint widget);
        [DllImport(Gtk)] internal static extern void gtk_widget_hide(nint widget);
        [DllImport(Gtk)] internal static extern void gtk_widget_destroy(nint widget);
        [DllImport(Gtk)] internal static extern void gtk_widget_queue_draw(nint widget);
        [DllImport(Gtk)] internal static extern void gtk_widget_set_can_focus(nint widget, int focus);
        [DllImport(Gtk)] internal static extern void gtk_widget_grab_focus(nint widget);
        [DllImport(Gtk)] internal static extern int gtk_widget_has_focus(nint widget);
        [DllImport(Gtk)] internal static extern void gtk_widget_add_events(nint widget, int mask);
        [DllImport(Gtk)] internal static extern void gtk_widget_set_tooltip_text(nint widget, string text);
        [DllImport(Gtk)] internal static extern nint gtk_widget_get_accessible(nint widget);
        [DllImport(Gtk)] internal static extern nint gtk_widget_get_style_context(nint widget);
        [DllImport(Gtk)] internal static extern nint gtk_widget_get_screen(nint widget);
        [DllImport(Gtk)] internal static extern nint gtk_css_provider_new();
        [DllImport(Gtk)] internal static extern int gtk_css_provider_load_from_data(nint provider, string data, nint length, nint error);
        [DllImport(Gtk)] internal static extern void gtk_style_context_add_class(nint context, string name);
        [DllImport(Gtk)] internal static extern void gtk_style_context_add_provider_for_screen(nint screen, nint provider, uint priority);
        [DllImport(Gtk)] internal static extern void gtk_style_context_remove_provider_for_screen(nint screen, nint provider);
        [DllImport(Gtk)] internal static extern void gtk_container_add(nint container, nint child);
        [DllImport(Gtk)] internal static extern void gtk_container_set_border_width(nint container, uint width);
        [DllImport(Gtk)] internal static extern nint gtk_scrolled_window_new(nint horizontal, nint vertical);
        [DllImport(Gtk)] internal static extern nint gtk_box_new(int orientation, int spacing);
        [DllImport(Gtk)] internal static extern void gtk_box_pack_start(nint box, nint child, int expand, int fill, uint padding);
        [DllImport(Gtk)] internal static extern void gtk_orientable_set_orientation(nint box, int orientation);
        [DllImport(Gtk)] internal static extern nint gtk_stack_new();
        [DllImport(Gtk)] internal static extern void gtk_stack_set_vhomogeneous(nint stack, int homogeneous);
        [DllImport(Gtk)] internal static extern void gtk_stack_add_titled(nint stack, nint child, string name, string title);
        [DllImport(Gtk)] internal static extern void gtk_stack_set_visible_child_name(nint stack, string name);
        [DllImport(Gtk)] internal static extern nint gtk_stack_get_visible_child_name(nint stack);
        [DllImport(Gtk)] internal static extern nint gtk_stack_switcher_new();
        [DllImport(Gtk)] internal static extern void gtk_stack_switcher_set_stack(nint switcher, nint stack);
        [DllImport(Gtk)] internal static extern nint gtk_flow_box_new();
        [DllImport(Gtk)] internal static extern void gtk_flow_box_set_selection_mode(nint flow, int mode);
        [DllImport(Gtk)] internal static extern void gtk_flow_box_set_homogeneous(nint flow, int homogeneous);
        [DllImport(Gtk)] internal static extern void gtk_flow_box_set_min_children_per_line(nint flow, uint min);
        [DllImport(Gtk)] internal static extern void gtk_flow_box_set_max_children_per_line(nint flow, uint max);
        [DllImport(Gtk)] internal static extern nint gtk_drawing_area_new();
        [DllImport(Gtk)] internal static extern nint gtk_label_new(string text);
        [DllImport(Gtk)] internal static extern void gtk_label_set_text(nint label, string text);
        [DllImport(Gtk)] internal static extern void gtk_label_set_xalign(nint label, float x);
        [DllImport(Gtk)] internal static extern void gtk_label_set_ellipsize(nint label, int mode);
        [DllImport(Gtk)] internal static extern void gtk_label_set_line_wrap(nint label, int wrap);
        [DllImport(Gtk)] internal static extern void gtk_label_set_max_width_chars(nint label, int width);
        [DllImport(Gtk)] internal static extern nint gtk_button_new_with_label(string label);
        [DllImport(Gtk)] internal static extern nint gtk_toggle_button_new();
        [DllImport(Gtk)] internal static extern void gtk_toggle_button_set_active(nint button, int active);
        [DllImport(Gtk)] internal static extern int gtk_toggle_button_get_active(nint button);
        [DllImport(Gtk)] internal static extern nint gtk_check_button_new_with_label(string label);
        [DllImport(Gtk)] internal static extern nint gtk_color_button_new();
        [DllImport(Gtk)] internal static extern void gtk_color_chooser_get_rgba(nint chooser, out Rgba rgba);
        [DllImport(Gtk)] internal static extern void gtk_color_chooser_set_rgba(nint chooser, in Rgba rgba);
        [DllImport(Gtk)] internal static extern nint gtk_combo_box_text_new();
        [DllImport(Gtk)] internal static extern void gtk_combo_box_text_append_text(nint combo, string text);
        [DllImport(Gtk)] internal static extern void gtk_combo_box_set_active(nint combo, int index);
        [DllImport(Gtk)] internal static extern int gtk_combo_box_get_active(nint combo);
        [DllImport(Gtk)] internal static extern nint gtk_scale_new_with_range(int orientation, double min, double max, double step);
        [DllImport(Gtk)] internal static extern void gtk_scale_set_draw_value(nint scale, int draw);
        [DllImport(Gtk)] internal static extern void gtk_range_set_value(nint range, double value);
        [DllImport(Gtk)] internal static extern double gtk_range_get_value(nint range);

        [DllImport(Gdk)] internal static extern nint gdk_display_get_default();
        [DllImport(Gdk)] internal static extern nint gdk_display_get_primary_monitor(nint display);
        [DllImport(Gdk)] internal static extern nint gdk_display_get_monitor(nint display, int index);
        [DllImport(Gdk)] internal static extern void gdk_monitor_get_workarea(nint monitor, out Rectangle area);
        [DllImport(Gdk)] internal static extern int gdk_event_get_button(nint e, out uint button);
        [DllImport(Gdk)] internal static extern int gdk_event_get_state(nint e, out uint state);
        [DllImport(Gdk)] internal static extern int gdk_event_get_keyval(nint e, out uint key);
        [DllImport(Gdk)] internal static extern int gdk_event_get_coords(nint e, out double x, out double y);
        [DllImport(Gdk)] internal static extern int gdk_rgba_parse(out Rgba rgba, string text);

        [DllImport(GObject)] internal static extern nuint g_signal_connect_data(nint instance, string signal, nint callback, nint data, nint destroy, uint flags);
        [DllImport(GObject)] internal static extern void g_object_unref(nint instance);

        [DllImport(Atk)] internal static extern void atk_object_set_name(nint obj, string name);
    }
}
