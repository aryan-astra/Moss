namespace Moss.Windows;

// One flag per resolved pixel in the headset's tight bounds.
// The renderer and the UI keep separate reusable copies.
internal sealed class HeadsetMask
{
    bool[] pixels = [];
    int width, height;

    internal Span<bool> Resize(int w, int h)
    {
        width = w;
        height = h;
        int count = width * height;
        if (pixels.Length < count) pixels = new bool[count + count / 2];
        return pixels.AsSpan(0, count);
    }

    public void CopyFrom(HeadsetMask? source)
    {
        if (source == null)
        {
            width = height = 0;
            return;
        }
        var target = Resize(source.width, source.height);
        source.pixels.AsSpan(0, target.Length).CopyTo(target);
    }

    public bool HitTest(Rectangle target, Point screen)
    {
        if (width == 0 || !target.Contains(screen)) return false;
        // Sample the center of the physical pixel, including when the host
        // enlarged a high-DPI frame after rendering it at its detail cap.
        int x = ((screen.X - target.X) * 2 + 1) * width / (target.Width * 2);
        int y = ((screen.Y - target.Y) * 2 + 1) * height / (target.Height * 2);
        return pixels[y * width + x];
    }
}
