using System.Runtime.InteropServices;

namespace Moss.Linux;

internal sealed partial class StudioWindow
{
    // Draw the landscape at the monitor's physical resolution only when its
    // allocation or scale changes. GTK supplies a logical-pixel Cairo context.
    private sealed class Meadow : IDisposable
    {
        private nint surface;
        private (int Width, int Height, int Scale) size;

        public void Paint(nint cr, int width, int height, int density, bool focused)
        {
            if (surface == 0 || size != (width, height, density))
            {
                Dispose();
                size = (width, height, density);
                surface = cairo_image_surface_create(0, width * density, height * density);
                cairo_surface_set_device_scale(surface, density, density);
                var scene = cairo_create(surface);
                try { Landscape(scene, width, height); }
                finally { cairo_destroy(scene); }
            }
            cairo_set_source_surface(cr, surface, 0, 0);
            cairo_paint(cr);
            if (focused)
            {
                Color(cr, 0x244234);
                cairo_rectangle(cr, 5, 5, width - 10, height - 10);
                cairo_stroke(cr);
                Color(cr, 0xfffcf4);
                cairo_rectangle(cr, 3, 3, width - 6, height - 6);
                cairo_stroke(cr);
            }
        }

        public void Dispose()
        {
            if (surface != 0) cairo_surface_destroy(surface);
            surface = 0;
        }

        private static void Landscape(nint cr, double w, double h)
        {
            const int pine = 0x244234;
            double unit = Math.Min(w / 340, h / 350);
            var sky = cairo_pattern_create_linear(0, 0, 0, h * .6);
            cairo_pattern_add_color_stop_rgb(sky, 0, 241d / 255, 240d / 255, 209d / 255);
            cairo_pattern_add_color_stop_rgb(sky, 1, 1, .83, .55);
            cairo_set_source(cr, sky);
            cairo_paint(cr);
            cairo_pattern_destroy(sky);

            Dot(w * .81, h * .18, 61 * unit, 0xfffcda, .26);
            Dot(w * .81, h * .18, 46 * unit, 0xfffcda, .36);
            Dot(w * .81, h * .18, 33 * unit, 0xfffbd0);
            Cloud(w * .16, h * .16, unit);
            Cloud(w * .93, h * .28, unit * .61);
            Cloud(w * .28, h * .29, unit * .39);

            Hill(0xdcc782, .36, .51, .07, .42);
            Hill(0xaeb87b, .31, .16, .62, .32);
            Hill(0x86a568, .40, .57, .24, .36);
            for (int i = 0; i <= 24; i++)
            {
                double x = w * i / 24;
                Fir(x, h * (.51 + .02 * Math.Cos(i)), unit * (64 - 39 * Math.Sin(Math.PI * i / 24) + 14 * Math.Cos(i * 4)), 0x6c925d);
            }
            Fir(w * .12, h * .58, 97 * unit, 0x558352);
            Fir(w * .025, h * .58, 145 * unit, 0x487750);
            Fir(w * .91, h * .57, 99 * unit, 0x527f50);
            Fir(w, h * .56, 138 * unit, 0x44734c);
            Hill(0xa7ba64, .54, .48, .65, .47);
            Hill(0xd8dc83, .60, .67, .47, .60);
            Hill(0xbdcf70, .59, .70, .58, .68);
            Hill(0x7da352, .64, .89, .92, .57);
            Hill(0x4b7945, .74, .79, 1, .69);
            Hill(pine, .84, .90, 1.01, .82);

            var random = new Random(37);
            for (int i = 0; i < 100; i++)
            {
                double edge = random.NextDouble() * .35;
                double x = w * (i % 2 == 0 ? edge : 1 - edge);
                double y = h * (.64 + edge * .54 + random.NextDouble() * .10);
                Dot(x, y, unit * (.6 + random.NextDouble() * 1.6), i % 4 == 0 ? 0xfffcf4 : i % 3 == 0 ? 0xffbb51 : 0xd8eb9e);
            }
            for (int i = 0; i < 8; i++)
            {
                double edge = i / 2 * .067 + .028;
                double x = i % 2 == 0 ? edge : 1 - edge;
                double y = .81 + .09 * Math.Sin(i * 4);
                double r = unit * (5 + i % 3);
                for (int j = 0; j < 5; j++)
                {
                    double t = j * Math.Tau / 5;
                    Dot(w * x + r * Math.Cos(t), h * y + r * Math.Sin(t), r * .63, 0xfffcf4);
                }
                Dot(w * x, h * y, r * .64, 0xeeb144);
            }

            void Hill(int color, double y0, double y1, double y2, double y3)
            {
                Color(cr, color);
                cairo_move_to(cr, 0, y0 * h);
                cairo_curve_to(cr, .3 * w, y1 * h, .7 * w, y2 * h, w, y3 * h);
                cairo_line_to(cr, w, h);
                cairo_line_to(cr, 0, h);
                cairo_fill(cr);
            }

            void Fir(double x, double y, double height, int color)
            {
                Color(cr, color);
                for (int j = 0; j < 4; j++)
                {
                    double top = y - height * (1 - j * .18), radius = (.09 + j * .041) * height;
                    cairo_move_to(cr, x, top);
                    cairo_line_to(cr, x + radius, top + .46 * height);
                    cairo_line_to(cr, x - radius, top + .46 * height);
                    cairo_fill(cr);
                }
            }

            void Cloud(double x, double y, double s)
            {
                Dot(x, y, 18 * s, 0xfff7d5);
                Dot(x - 19 * s, y + 4 * s, 13 * s, 0xfff7d5);
                Dot(x + 22 * s, y + 7 * s, 11 * s, 0xfff7d5);
                cairo_rectangle(cr, x - 41 * s, y + 7 * s, 84 * s, 11 * s);
                cairo_fill(cr);
            }

            void Dot(double x, double y, double radius, int color, double alpha = 1)
            {
                Color(cr, color, alpha);
                cairo_arc(cr, x, y, radius, 0, Math.Tau);
                cairo_fill(cr);
            }
        }

        private static void Color(nint cr, int rgb, double alpha = 1) =>
            cairo_set_source_rgba(cr, (rgb >> 16) / 255d, ((rgb >> 8) & 255) / 255d, (rgb & 255) / 255d, alpha);

        private const string Cairo = "libcairo.so.2";
        [DllImport(Cairo)] private static extern nint cairo_image_surface_create(int format, int width, int height);
        [DllImport(Cairo)] private static extern void cairo_surface_set_device_scale(nint surface, double x, double y);
        [DllImport(Cairo)] private static extern void cairo_surface_destroy(nint surface);
        [DllImport(Cairo)] private static extern nint cairo_create(nint surface);
        [DllImport(Cairo)] private static extern void cairo_destroy(nint cr);
        [DllImport(Cairo)] private static extern void cairo_set_source_surface(nint cr, nint surface, double x, double y);
        [DllImport(Cairo)] private static extern nint cairo_pattern_create_linear(double x1, double y1, double x2, double y2);
        [DllImport(Cairo)] private static extern void cairo_pattern_add_color_stop_rgb(nint pattern, double offset, double r, double g, double b);
        [DllImport(Cairo)] private static extern void cairo_pattern_destroy(nint pattern);
        [DllImport(Cairo)] private static extern void cairo_set_source(nint cr, nint pattern);
        [DllImport(Cairo)] private static extern void cairo_set_source_rgba(nint cr, double r, double g, double b, double a);
        [DllImport(Cairo)] private static extern void cairo_paint(nint cr);
        [DllImport(Cairo)] private static extern void cairo_move_to(nint cr, double x, double y);
        [DllImport(Cairo)] private static extern void cairo_line_to(nint cr, double x, double y);
        [DllImport(Cairo)] private static extern void cairo_curve_to(nint cr, double x1, double y1, double x2, double y2, double x3, double y3);
        [DllImport(Cairo)] private static extern void cairo_arc(nint cr, double x, double y, double radius, double start, double end);
        [DllImport(Cairo)] private static extern void cairo_rectangle(nint cr, double x, double y, double width, double height);
        [DllImport(Cairo)] private static extern void cairo_fill(nint cr);
        [DllImport(Cairo)] private static extern void cairo_stroke(nint cr);
    }
}
