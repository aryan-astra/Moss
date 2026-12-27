using System.Runtime.InteropServices;

namespace Moss.Linux;

internal sealed partial class PetRenderer
{
    const string Cairo = "libcairo.so.2";
    [DllImport(Cairo)] static extern nint cairo_image_surface_create(int format, int width, int height);
    [DllImport(Cairo)] static extern int cairo_image_surface_get_format(nint surface);
    [DllImport(Cairo)] static extern int cairo_image_surface_get_stride(nint surface);
    [DllImport(Cairo)] static extern nint cairo_image_surface_get_data(nint surface);
    [DllImport(Cairo)] static extern void cairo_surface_get_device_scale(nint surface, out double sx, out double sy);
    [DllImport(Cairo)] static extern void cairo_surface_flush(nint surface);
    [DllImport(Cairo)] static extern void cairo_surface_mark_dirty(nint surface);
    [DllImport(Cairo)] static extern void cairo_surface_destroy(nint surface);
    [DllImport(Cairo)] static extern int cairo_surface_status(nint surface);
    [DllImport(Cairo)] static extern nint cairo_create(nint surface);
    [DllImport(Cairo)] static extern void cairo_destroy(nint cr);
    [DllImport(Cairo)] static extern int cairo_status(nint cr);
    [DllImport(Cairo)] static extern nint cairo_status_to_string(int status);
    [DllImport(Cairo)] static extern nint cairo_get_target(nint cr);
    [DllImport(Cairo)] static extern void cairo_save(nint cr);
    [DllImport(Cairo)] static extern void cairo_restore(nint cr);
    [DllImport(Cairo)] static extern void cairo_translate(nint cr, double x, double y);
    [DllImport(Cairo)] static extern void cairo_scale(nint cr, double x, double y);
    [DllImport(Cairo)] static extern void cairo_rotate(nint cr, double radians);
    [DllImport(Cairo)] static extern void cairo_set_operator(nint cr, int op);
    [DllImport(Cairo)] static extern void cairo_set_source_surface(nint cr, nint surface, double x, double y);
    [DllImport(Cairo)] static extern void cairo_set_source(nint cr, nint pattern);
    [DllImport(Cairo)] static extern void cairo_set_source_rgba(nint cr, double r, double g, double b, double a);
    [DllImport(Cairo)] static extern void cairo_paint(nint cr);
    [DllImport(Cairo)] static extern void cairo_new_path(nint cr);
    [DllImport(Cairo)] static extern void cairo_move_to(nint cr, double x, double y);
    [DllImport(Cairo)] static extern void cairo_line_to(nint cr, double x, double y);
    [DllImport(Cairo)] static extern void cairo_curve_to(nint cr, double x1, double y1, double x2, double y2, double x3, double y3);
    [DllImport(Cairo)] static extern void cairo_arc(nint cr, double x, double y, double r, double start, double end);
    [DllImport(Cairo)] static extern void cairo_close_path(nint cr);
    [DllImport(Cairo)] static extern void cairo_path_extents(nint cr, out double x0, out double y0, out double x1, out double y1);
    [DllImport(Cairo)] static extern void cairo_clip_preserve(nint cr);
    [DllImport(Cairo)] static extern void cairo_fill_preserve(nint cr);
    [DllImport(Cairo)] static extern void cairo_fill(nint cr);
    [DllImport(Cairo)] static extern void cairo_set_line_cap(nint cr, int cap);
    [DllImport(Cairo)] static extern void cairo_set_line_join(nint cr, int join);
    [DllImport(Cairo)] static extern void cairo_set_line_width(nint cr, double width);
    [DllImport(Cairo)] static extern void cairo_stroke_preserve(nint cr);
    [DllImport(Cairo)] static extern void cairo_stroke(nint cr);
    [DllImport(Cairo)] static extern nint cairo_pattern_create_linear(double x0, double y0, double x1, double y1);
    [DllImport(Cairo)] static extern void cairo_pattern_add_color_stop_rgba(nint pattern, double offset, double r, double g, double b, double a);
    [DllImport(Cairo)] static extern void cairo_pattern_destroy(nint pattern);

    // The roster's short calls use ASCII. Keep the glyphs as paths so Cairo
    // composites antialiased edges onto a transparent background.
    [StructLayout(LayoutKind.Sequential)]
    struct TextExtents { public double Left, Top, Width, Height, XAdvance, YAdvance; }
    [DllImport(Cairo)] static extern void cairo_select_font_face(nint cr, [MarshalAs(UnmanagedType.LPUTF8Str)] string family, int slant, int weight);
    [DllImport(Cairo)] static extern void cairo_set_font_size(nint cr, double size);
    [DllImport(Cairo)] static extern void cairo_text_extents(nint cr, [MarshalAs(UnmanagedType.LPUTF8Str)] string text, out TextExtents extents);
    [DllImport(Cairo)] static extern void cairo_text_path(nint cr, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
}
