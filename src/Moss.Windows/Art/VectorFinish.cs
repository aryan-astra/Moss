using System.Drawing.Imaging;
using Moss.Core;

namespace Moss.Windows;

internal sealed partial class VectorCanvas
{
    readonly BitmapData bitmapData = new();

    unsafe void Finish(Bitmap image, Preferences options, Pose pose, float shelter, float inset)
    {
        int size = image.Width;
        image.LockBits(new(0, 0, size, size), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb, bitmapData);
        try
        {
            var pixels = new Span<uint>((void*)bitmapData.Scan0, size * size);
            // With no ink on the individual pieces, a soft shadow just outside
            // the single white rim keeps pale coats visible on a light desktop.
            FinishPixels(pixels, size, options, pose, shelter, inset, rimShadow: .42f, deepShadow: true);
        }
        finally { image.UnlockBits(bitmapData); }
    }
}
