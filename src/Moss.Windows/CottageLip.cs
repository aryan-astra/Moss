using System.Drawing.Imaging;

namespace Moss.Windows;

// Snapshot the finished foreground once. A new mask, move or fade changes
// record equality so a stationary head's hit surface can be refreshed too.
internal readonly record struct CottageLip
{
    private const int Threshold = 200;
    private readonly byte[]? alpha;
    private readonly Size size;
    private Point Location { get; init; }
    private byte Opacity { get; init; }

    public unsafe CottageLip(Bitmap front)
    {
        size = front.Size;
        Opacity = 255;
        alpha = new byte[checked(size.Width * size.Height)];
        var data = front.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            for (int y = 0; y < size.Height; y++)
            {
                var row = (byte*)data.Scan0 + y * data.Stride;
                for (int x = 0; x < size.Width; x++)
                    alpha[y * size.Width + x] = row[x * 4 + 3];
            }
        }
        finally { front.UnlockBits(data); }
    }

    public CottageLip At(Point location, byte opacity) => alpha == null || opacity < Threshold
        ? default : this with { Location = location, Opacity = opacity };

    public bool Contains(Point screen)
    {
        int x = screen.X - Location.X, y = screen.Y - Location.Y;
        return alpha != null && (uint)x < size.Width && (uint)y < size.Height &&
            alpha[y * size.Width + x] * Opacity >= Threshold * 255;
    }
}
