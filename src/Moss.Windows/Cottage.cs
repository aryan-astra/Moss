using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Moss.Core;

namespace Moss.Windows;

internal sealed class Cottage : IDisposable
{
    private readonly Overlay overlay = new();
    private Bitmap? frame, house;
    private Species lastPet;
    private Point position;
    private float lastTime, lastProgress;
    private bool lastReduced;
    private nint above;

    public bool Visible { get; private set; }

    public void Show(Species pet, PointF ground, Rectangle area, float scale, float progress, float time, bool reducedMotion)
    {
        Rectangle bounds = Placement(ground, area, scale);
        if (bounds.IsEmpty || !float.IsFinite(progress) || !float.IsFinite(time))
        {
            Hide();
            return;
        }
        progress = Math.Clamp(progress, 0, 1);
        bool ready = progress == 1;
        bool changed = !Visible || pet != lastPet || frame?.Size != bounds.Size ||
            reducedMotion != lastReduced || ready != (lastProgress == 1) || progress < lastProgress;

        // The occupied house only needs a few frames per second for its fire and flag.
        bool reuse = ready
            ? reducedMotion || time - lastTime < .1f
            : progress == lastProgress || (time - lastTime < .04f && progress - lastProgress < .005f);
        if (!changed && time >= lastTime && reuse)
        {
            if (position != bounds.Location) overlay.Move(position = bounds.Location);
            return;
        }

        if (frame?.Size != bounds.Size)
        {
            frame?.Dispose();
            frame = NewFrame(bounds.Size);
        }
        if (changed)
        {
            house?.Dispose();
            house = null;
        }
        if (ready && house is null)
        {
            house = NewFrame(bounds.Size);
            CottageArt.Build(house, pet, 1, reducedMotion);
        }
        if (house is null) CottageArt.Build(frame, pet, progress, reducedMotion);
        else CottageArt.Occupy(frame, house, time, reducedMotion);

        overlay.Show(frame, bounds.Location, 255);
        position = bounds.Location;
        lastPet = pet;
        lastReduced = reducedMotion;
        lastProgress = progress;
        lastTime = time;
        Visible = true;
    }

    internal static Rectangle Placement(PointF ground, Rectangle area, float scale)
    {
        if (!float.IsFinite(ground.X) || !float.IsFinite(ground.Y) || !float.IsFinite(scale)) return Rectangle.Empty;
        scale = Math.Min(Math.Min(scale, 6), Math.Min(area.Width / 288f, area.Height / 264f));
        if (scale < .1f) return Rectangle.Empty;
        int width = (int)MathF.Round(288 * scale), height = (int)MathF.Round(264 * scale);
        int x = (int)MathF.Round(ground.X - width / 2f), y = (int)MathF.Round(ground.Y - height * 244f / 264);
        return new(Math.Clamp(x, area.Left, area.Right - width), Math.Clamp(y, area.Top, area.Bottom - height), width, height);
    }

    private static Bitmap NewFrame(Size size) => new(size.Width, size.Height, PixelFormat.Format32bppPArgb);

    internal void PlaceBehind(nint window)
    {
        if (!Visible || window == 0 || window == above) return;
        const uint noSize = 1, noMove = 2, noActivate = 16;
        if (SetWindowPos(overlay.Handle, window, 0, 0, 0, 0, noSize | noMove | noActivate)) above = window;
    }

    public void Hide()
    {
        overlay.Hide();
        Visible = false;
        above = 0;
        house?.Dispose();
        frame?.Dispose();
        house = frame = null;
    }

    public void Dispose()
    {
        Hide();
        overlay.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
