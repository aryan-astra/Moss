using System.Runtime.InteropServices;

namespace Moss.Linux;

internal sealed partial class DesktopPet
{
    const string Gtk = "libgtk-3.so.0", Gdk = "libgdk-3.so.0";
    const string Object = "libgobject-2.0.so.0", Cairo = "libcairo.so.2";

    [StructLayout(LayoutKind.Sequential)]
    struct WorkArea
    {
        public int X, Y, Width, Height;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int DrawHandler(nint widget, nint cr, nint data);

    [DllImport(Object)] static extern nint g_type_name_from_instance(nint instance);
    [DllImport(Object)] static extern nuint g_signal_connect_data(nint instance, string signal,
        DrawHandler callback, nint data, nint notify, int flags);

    [DllImport(Gdk)] static extern nint gdk_display_get_default();
    [DllImport(Gdk)] static extern int gdk_display_is_closed(nint display);
    [DllImport(Gdk)] static extern int gdk_display_supports_input_shapes(nint display);
    [DllImport(Gdk)] static extern nint gdk_display_get_default_screen(nint display);
    [DllImport(Gdk)] static extern nint gdk_screen_get_rgba_visual(nint screen);
    [DllImport(Gdk)] static extern int gdk_screen_is_composited(nint screen);
    [DllImport(Gdk)] static extern nint gdk_screen_get_root_window(nint screen);
    [DllImport(Gdk)] static extern nint gdk_display_get_default_seat(nint display);
    [DllImport(Gdk)] static extern nint gdk_seat_get_pointer(nint seat);
    [DllImport(Gdk)] static extern nint gdk_window_get_device_position(nint window, nint device,
        out int x, out int y, out uint mask);
    [DllImport(Gdk)] static extern void gdk_window_get_user_data(nint window, out nint owner);
    [DllImport(Gdk)] static extern nint gdk_display_get_monitor_at_point(nint display, int x, int y);
    [DllImport(Gdk)] static extern void gdk_monitor_get_workarea(nint monitor, out WorkArea area);
    [DllImport(Gdk)] static extern nint gdk_x11_display_get_xdisplay(nint display);
    [DllImport("libX11.so.6")] static extern int XQueryExtension(nint display, string name,
        out int opcode, out int firstEvent, out int firstError);
    [DllImport("libXext.so.6")] static extern int DPMSInfo(nint display, out ushort level, out byte enabled);

    [DllImport(Gtk)] static extern nint gtk_window_new(int type);
    [DllImport(Gtk)] static extern void gtk_window_set_title(nint window, string title);
    [DllImport(Gtk)] static extern void gtk_window_set_accept_focus(nint window, int accept);
    [DllImport(Gtk)] static extern void gtk_window_set_focus_on_map(nint window, int focus);
    [DllImport(Gtk)] static extern void gtk_window_set_decorated(nint window, int decorated);
    [DllImport(Gtk)] static extern void gtk_window_set_type_hint(nint window, int hint);
    [DllImport(Gtk)] static extern void gtk_window_resize(nint window, int width, int height);
    [DllImport(Gtk)] static extern void gtk_window_move(nint window, int x, int y);
    [DllImport(Gtk)] static extern void gtk_widget_set_app_paintable(nint widget, int paintable);
    [DllImport(Gtk)] static extern void gtk_widget_set_visual(nint widget, nint visual);
    [DllImport(Gtk)] static extern void gtk_widget_input_shape_combine_region(nint widget, nint region);
    [DllImport(Gtk)] static extern int gtk_widget_get_scale_factor(nint widget);
    [DllImport(Gtk)] static extern void gtk_widget_show(nint widget);
    [DllImport(Gtk)] static extern void gtk_widget_hide(nint widget);
    [DllImport(Gtk)] static extern void gtk_widget_queue_draw(nint widget);
    [DllImport(Gtk)] static extern void gtk_widget_destroy(nint widget);

    [DllImport(Cairo)] static extern nint cairo_region_create();
    [DllImport(Cairo)] static extern void cairo_region_destroy(nint region);
    [DllImport(Cairo)] static extern nint cairo_image_surface_create(int format, int width, int height);
    [DllImport(Cairo)] static extern void cairo_surface_set_device_scale(nint surface, double sx, double sy);
    [DllImport(Cairo)] static extern void cairo_surface_destroy(nint surface);
    [DllImport(Cairo)] static extern nint cairo_create(nint surface);
    [DllImport(Cairo)] static extern void cairo_destroy(nint cr);
    [DllImport(Cairo)] static extern void cairo_set_operator(nint cr, int op);
    [DllImport(Cairo)] static extern void cairo_set_source_surface(nint cr, nint surface, double x, double y);
    [DllImport(Cairo)] static extern void cairo_paint(nint cr);
}
