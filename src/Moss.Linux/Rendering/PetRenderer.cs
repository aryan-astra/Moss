using System.Drawing;
using System.Runtime.InteropServices;
using Moss.Core;

namespace Moss.Linux;

internal sealed partial class PetRenderer : LiveFrame, IDisposable
{
    const int Argb32 = 0, Clear = 0, Over = 2, Round = 1;
    readonly LiveArt art = new();
    nint surface, spare, canvas;
    int size, spareSize;

    internal void Draw(nint cr, Preferences preferences, Pose pose, double centerX, double centerY, double scale)
    {
        if (cr == 0) throw new ArgumentNullException(nameof(cr));
        if (!double.IsFinite(scale) || scale <= 0) throw new ArgumentOutOfRangeException(nameof(scale));
        pose = pose with { ReducedMotion = preferences.ReducedMotion || pose.ReducedMotion };
        var commands = art.Record(preferences, pose);

        // Match the display's physical pixels even when GTK works in logical
        // coordinates. Downsample small pets from twice the target resolution.
        cairo_surface_get_device_scale(cairo_get_target(cr), out double sx, out double sy);
        int pixels = (int)Math.Clamp(Math.Round(220 * scale * Math.Max(sx, sy)), 32, 1536);
        Resize(pixels <= 264 ? pixels * 2 : pixels);
        canvas = cairo_create(surface);
        try
        {
            Check(cairo_status(canvas));
            cairo_set_operator(canvas, Clear);
            cairo_paint(canvas);
            cairo_set_operator(canvas, Over);
            cairo_scale(canvas, size / 220d, size / 220d);
            cairo_set_line_cap(canvas, Round);
            cairo_set_line_join(canvas, Round);
            BeginFrame(preferences);
            Replay(commands, preferences);
            Check(cairo_status(canvas));
            Finish(preferences, pose);
            if (pose.Listening) Headphones(pose);
            if (preferences.Effects) Accents(preferences, pose);
            Check(cairo_status(canvas));
        }
        finally
        {
            cairo_destroy(canvas);
            canvas = 0;
        }

        // Paint with OVER and leave the caller's path, clip and transform intact.
        cairo_save(cr);
        try
        {
            cairo_set_operator(cr, Over);
            cairo_translate(cr, centerX - 110 * scale, centerY - 110 * scale);
            cairo_scale(cr, 220 * scale / size, 220 * scale / size);
            cairo_set_source_surface(cr, surface, 0, 0);
            cairo_paint(cr);
        }
        finally { cairo_restore(cr); }
        Check(cairo_status(cr));
    }

    void Resize(int requested)
    {
        if (requested == size) return;
        // The Studio and the X11 overlay alternate on one GTK thread. Keep
        // their two working sizes so neither allocates a new image every tick.
        if (requested == spareSize)
        {
            (surface, spare) = (spare, surface);
            (size, spareSize) = (spareSize, size);
            return;
        }
        var next = cairo_image_surface_create(Argb32, requested, requested);
        try
        {
            Check(cairo_surface_status(next));
            if (cairo_image_surface_get_format(next) != Argb32 ||
                cairo_image_surface_get_stride(next) != requested * sizeof(uint))
                throw new InvalidOperationException("Expected a packed ARGB32 image.");
        }
        catch
        {
            cairo_surface_destroy(next);
            throw;
        }
        if (spare != 0) cairo_surface_destroy(spare);
        spare = surface;
        spareSize = size;
        surface = next;
        size = requested;
    }

    unsafe void Finish(Preferences options, Pose pose)
    {
        cairo_surface_flush(surface);
        Check(cairo_surface_status(surface));
        var data = cairo_image_surface_get_data(surface);
        if (data == 0) throw new InvalidOperationException("Missing Cairo artwork pixels.");
        try { FinishPixels(new Span<uint>((void*)data, checked(size * size)), size, options, pose); }
        finally { cairo_surface_mark_dirty(surface); }
    }

    protected override double PathWidth
    {
        get
        {
            cairo_path_extents(canvas, out double left, out _, out double right, out _);
            return right - left;
        }
    }

    // commands.js transforms all geometry into model space. Canvas paths
    // survive fill, stroke and clip, including when the next command extends
    // the previous path. Only the clip stack needs native save/restore.
    void Replay(ReadOnlySpan<double> data, Preferences options)
    {
        int i = 0, depth = 0;
        while (i < data.Length)
        {
            switch (data[i++])
            {
                case 0 when i == data.Length && depth == 0:
                    cairo_new_path(canvas);
                    return;
                case 1:
                    cairo_new_path(canvas);
                    break;
                case 2:
                    cairo_move_to(canvas, data[i++], data[i++]);
                    break;
                case 3:
                    cairo_line_to(canvas, data[i++], data[i++]);
                    break;
                case 4:
                    cairo_curve_to(canvas, data[i++], data[i++], data[i++], data[i++], data[i++], data[i++]);
                    break;
                case 5:
                    cairo_close_path(canvas);
                    break;
                case 6:
                    Source(Tint(data[i++], options));
                    cairo_fill_preserve(canvas);
                    break;
                case 7:
                    Source(Tint(data[i++], options));
                    double width = data[i++];
                    if (width > 0)
                    {
                        cairo_set_line_width(canvas, width);
                        cairo_stroke_preserve(canvas);
                    }
                    break;
                case 8:
                    Anchor((int)data[i++], new PointF((float)data[i++], (float)data[i++]), (float)data[i++]);
                    break;
                case 9:
                    cairo_save(canvas);
                    cairo_clip_preserve(canvas);
                    depth++;
                    break;
                case 10 when depth > 0:
                    cairo_restore(canvas);
                    depth--;
                    break;
                case 11:
                    double x0 = data[i++], y0 = data[i++], x1 = data[i++], y1 = data[i++];
                    int count = checked((int)data[i++] * 2);
                    Gradient(x0, y0, x1, y1, data.Slice(i, count), options);
                    i += count;
                    break;
                default:
                    throw new InvalidDataException($"Invalid drawing command {data[i - 1]}.");
            }
        }
        throw new InvalidDataException("Incomplete artwork frame.");
    }

    void Source(Color c) => cairo_set_source_rgba(canvas, c.R / 255d, c.G / 255d, c.B / 255d, c.A / 255d);

    void Gradient(double x0, double y0, double x1, double y1, ReadOnlySpan<double> stops, Preferences options)
    {
        if (stops.IsEmpty || (x0 == x1 && y0 == y1)) return;
        var pattern = cairo_pattern_create_linear(x0, y0, x1, y1);
        try
        {
            for (int j = 0; j < stops.Length; j += 2)
            {
                var c = Tint(stops[j + 1], options);
                cairo_pattern_add_color_stop_rgba(pattern, stops[j], c.R / 255d, c.G / 255d, c.B / 255d, c.A / 255d);
            }
            cairo_set_source(canvas, pattern);
            cairo_fill_preserve(canvas);
        }
        finally { cairo_pattern_destroy(pattern); }
    }

    static void Check(int status)
    {
        if (status != 0)
            throw new InvalidOperationException("Cairo failed to draw Moss. " + Marshal.PtrToStringUTF8(cairo_status_to_string(status)));
    }

    public void Dispose()
    {
        if (surface != 0) cairo_surface_destroy(surface);
        if (spare != 0) cairo_surface_destroy(spare);
        surface = spare = 0;
        size = spareSize = 0;
        art.Dispose();
    }
}
