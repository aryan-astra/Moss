using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Moss.Core;

namespace Moss.Windows;

internal sealed class Cottage : IDisposable
{
    private readonly Overlay overlay = new();
    private Overlay? rim;
    private Bitmap? frame, house, foreground;
    private CottageLip lip;
    private byte rimOpacity;
    private Species lastPet;
    private HomeDecor lastDecor;
    private CottageArt.Visit lastVisit;
    private Point position;
    private float lastTime, lastProgress, ambientTime;
    private bool lastReduced;
    private nint above;

    public bool Visible { get; private set; }
    public CottageLip Lip => lip.At(position, rimOpacity);

    public void Show(Species pet, PointF ground, Rectangle area, float scale, float progress, float time,
        bool reducedMotion, float inside = 0, HomeDecor decor = HomeDecor.Natural, Pose pose = default)
    {
        Rectangle bounds = Placement(ground, area, scale);
        if (bounds.IsEmpty || !float.IsFinite(progress) || !float.IsFinite(time) || !float.IsFinite(inside))
        {
            Hide();
            return;
        }
        progress = Math.Clamp(progress, 0, 1);
        bool ready = progress == 1;
        bool changed = !Visible || pet != lastPet || decor != lastDecor || frame?.Size != bounds.Size ||
            reducedMotion != lastReduced || ready != (lastProgress == 1) || progress < lastProgress;

        // Refresh the room on contact and settle, then leave the empty house
        // quiet. The foreground and its hit mask move independently below.
        var visit = CottageArt.Visit.From(inside, pose, reducedMotion);
        bool reuse = ready
            ? visit == lastVisit && (reducedMotion || time - lastTime < visit.Interval)
            : progress == lastProgress || (time - lastTime < .04f && progress - lastProgress < .005f);
        if (!changed && time >= lastTime && reuse)
        {
            if (position != bounds.Location) overlay.Move(bounds.Location);
            UpdateRim(bounds.Location, inside);
            position = bounds.Location;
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
            foreground?.Dispose();
            house = foreground = null;
            lip = default;
            HideRim();
        }
        if (ready && house is null)
        {
            foreground = NewFrame(bounds.Size);
            CottageArt.Front(foreground, pet, decor);
            lip = new CottageLip(foreground);
            house = NewFrame(bounds.Size);
            CottageArt.Build(house, pet, 1, reducedMotion, foreground, decor);
        }
        if (house is null) CottageArt.Build(frame, pet, progress, reducedMotion, decor: decor);
        else
        {
            // Slow the breeze with the refresh cadence so a bee or petal
            // never jumps halfway across the room between quiet frames.
            if (changed || time < lastTime) ambientTime = 0;
            else ambientTime += Math.Min(.12f, (time - lastTime) * (.1f / lastVisit.Interval));
            CottageArt.Occupy(frame, house, ambientTime, reducedMotion, visit);
        }

        overlay.Show(frame, bounds.Location, 255);
        UpdateRim(bounds.Location, inside);
        position = bounds.Location;
        lastPet = pet;
        lastDecor = decor;
        lastVisit = visit;
        lastReduced = reducedMotion;
        lastProgress = progress;
        lastTime = time;
        Visible = true;
    }

    private void UpdateRim(Point location, float inside)
    {
        byte opacity = CottageArt.Occlusion(inside);
        if (foreground == null || opacity == 0)
        {
            HideRim();
            return;
        }
        rim ??= new Overlay();
        if (rimOpacity != opacity)
        {
            rim.Show(foreground, location, opacity);
            if (rimOpacity == 0) above = 0;
            rimOpacity = opacity;
        }
        else if (position != location) rim.Move(location);
    }

    private void HideRim()
    {
        if (rimOpacity == 0) return;
        rim?.Hide();
        rimOpacity = 0;
        above = 0;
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
        const uint keep = noSize | noMove | noActivate;
        // Only reorder our own click-through windows. Inserting the rim just
        // beneath the pet first preserves anything already above the pet.
        if (rimOpacity > 0 && rim != null)
        {
            if (!SetWindowPos(rim.Handle, window, 0, 0, 0, 0, keep)) return;
            if (!SetWindowPos(window, rim.Handle, 0, 0, 0, 0, keep)) return;
        }
        if (SetWindowPos(overlay.Handle, window, 0, 0, 0, 0, keep)) above = window;
    }

    public void Hide()
    {
        overlay.Hide();
        HideRim();
        Visible = false;
        above = 0;
        house?.Dispose();
        frame?.Dispose();
        foreground?.Dispose();
        house = frame = foreground = null;
        lip = default;
    }

    public void Dispose()
    {
        Hide();
        rim?.Dispose();
        overlay.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
