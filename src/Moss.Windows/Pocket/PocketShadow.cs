using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static System.MathF;

namespace Moss.Windows;

// Keep the form's native drop target, scroll bar and rounded hit region
// untouched. The separate, nonactivating Overlay passes all input through.
internal sealed class PocketShadow : Overlay
{
    private float scale;

    internal void ShowBehind(nint panel, Rectangle bounds, float dpi, byte opacity)
    {
        int margin = Margin(dpi);
        bounds.Inflate(margin, margin);
        if (FrameSize != bounds.Size || scale != dpi)
        {
            using var frame = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb);
            Paint(frame, dpi);
            Prepare(frame);
            scale = dpi;
        }

        // The opening animation can move and fade the same premultiplied surface.
        Present(bounds.Location, FrameSize, opacity);
        PlaceBehind(panel);
    }

    internal void PlaceBehind(nint panel)
    {
        const uint previous = 3, noSize = 1, noMove = 2, noActivate = 16;
        if (GetWindow(Handle, previous) != panel &&
            !SetWindowPos(Handle, panel, 0, 0, 0, 0, noSize | noMove | noActivate)) Hide();
    }

    internal static int Margin(float dpi) => (int)Ceiling(24 * dpi);

    internal static unsafe void Paint(Bitmap frame, float dpi)
    {
        int w = frame.Width, h = frame.Height, margin = Margin(dpi);
        const float r = PocketPanel.CornerRadius;
        float innerX = (w * .5f - margin) / dpi - r, innerY = (h * .5f - margin) / dpi - r;
        float inset = Max(0, r - 1 / dpi);
        var data = frame.LockBits(new(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            for (int y = 0; y < h; y++)
            {
                var row = (uint*)((byte*)data.Scan0 + y * data.Stride);
                float v = (y + .5f - h * .5f) / dpi;
                float edge = Max(0, Abs(v) - innerY);
                float contact = Max(0, Abs(v - 1) - innerY);
                float diffuse = Max(0, Abs(v - 5) - innerY);
                for (int x = 0; x < w; x++)
                {
                    float dx = Max(0, Abs(x + .5f - w * .5f) / dpi - innerX);
                    float xx = dx * dx;
                    // Leave the middle clear so the paper stays light as it fades in.
                    if (xx + edge * edge < inset * inset) { row[x] = 0; continue; }
                    // Smooth falloff from two rounded silhouettes, in logical pixels.
                    float near = Sqrt(xx + contact * contact) - r;
                    float far = Sqrt(xx + diffuse * diffuse) - r;
                    uint a = (uint)Round(28 / (1 + Exp(near / 1.3f)) + 38 / (1 + Exp(far / 4)));
                    row[x] = a << 24 | a / 16 << 16 | a / 7 << 8 | a / 8;
                }
            }
        }
        finally { frame.UnlockBits(data); }
    }

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint direction);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
