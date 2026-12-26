using System.Drawing.Imaging;

namespace Moss.Windows;

// Only the headset gets a hit surface. The body, world, and transparent
// bitmap padding remain click-through. Alpha 1 makes the target hit-testable
// by Windows without painting a second copy of the artwork.
internal sealed class HeadsetTarget : IDisposable
{
    Overlay? window;
    Bitmap? mask;
    Rectangle previous;

    public void Show(Rectangle target)
    {
        if (target == previous) return;
        bool resize = target.Size != previous.Size;
        previous = target;
        if (target.IsEmpty) { window?.Hide(); return; }
        window ??= new Overlay(interactive: true);
        if (!resize)
        {
            window.Move(target.Location);
            return;
        }
        if (mask?.Size != target.Size)
        {
            mask?.Dispose();
            mask = new(target.Width, target.Height, PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(mask);
            g.Clear(Color.White);
        }
        window.Show(mask, target.Location, 1);
    }

    public void Dispose()
    {
        mask?.Dispose();
        window?.Dispose();
    }
}
