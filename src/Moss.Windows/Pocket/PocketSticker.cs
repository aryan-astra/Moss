namespace Moss.Windows;

// Reuse the cheek HWND for native drops. Empty space, including the floor
// shadow, must remain click-through even when the pet grows on drag enter.
internal readonly record struct PocketHit(CompanionView? View, int Revision, Rectangle Bounds,
    Rectangle Badge, Rectangle Entry, bool Receiving)
{
    public bool Enabled => View != null && !Bounds.IsEmpty;
    // A drop can land on a soft fringe. Opening the pocket takes a solid
    // pixel, so a translucent contact shadow can't block Explorer.
    internal const byte RevealThreshold = 184;
    public bool CanReveal(Point p) => !Receiving && !ToyAreas.Inside(Badge, p) && View?.Painted(p, RevealThreshold) == true;
    public bool Contains(Point p) => Enabled &&
        (Receiving && View!.Painted(p) || ToyAreas.Inside(Badge, p) || Entry.Contains(p));
}

internal sealed class PocketSticker : Overlay
{
    readonly PocketBadge art = new();
    readonly Action<Graphics> draw;
    int count;
    float zoom, reveal;
    bool still;
    PocketPose pose;
    Rectangle box;
    public Rectangle Badge { get; private set; }

    public PocketSticker() => draw = Paint;

    public void ShowBeside(Rectangle body, Rectangle work, float dpi, int items,
        PocketPose motion, bool reducedMotion, bool pin, float amount)
    {
        if (body.IsEmpty || work.IsEmpty)
        {
            Hide();
            return;
        }
        float factor = Math.Clamp(Math.Min(body.Height, body.Width) / (94f * dpi), .68f, 1f) * dpi;
        int size = Math.Max(1, (int)MathF.Round(48 * factor));
        int half = size / 2;
        // Keep the paper just clear of the cheek, attached at hip height.
        int x = body.Right - size / 10;
        if (x + size - half > work.Right && body.Left - work.Left > work.Right - body.Right)
            x = body.Left + size / 10;
        int cx = Math.Clamp(x, work.Left + half, Math.Max(work.Left + half, work.Right - size + half));
        int cy = Math.Clamp(body.Bottom - size / 5, work.Top + half, Math.Max(work.Top + half, work.Bottom - size + half));
        var next = new Rectangle(cx - half, cy - half, size, size);
        if (pin && !box.IsEmpty && work.Contains(box)) next = box;
        size = next.Width;
        cx = next.Left + size / 2;
        cy = next.Top + size / 2;
        // Leave the small paper at its natural scale. Give it a forgiving
        // pointer target even on the smallest pet and at high display scales.
        int r = (int)MathF.Ceiling(Math.Max(14 * dpi, size * .32f));
        Badge = new(cx - r, cy - r, r * 2, r * 2);
        if (next.Size == box.Size && count == items && pose == motion && reducedMotion == still && reveal == amount)
        {
            if (box.Location != next.Location) Move(next.Location);
        }
        else
        {
            count = items;
            pose = motion;
            still = reducedMotion;
            reveal = amount;
            zoom = size / 48f;
            PaintLayer(next, draw);
        }
        box = next;
    }

    void Paint(Graphics g)
    {
        g.ScaleTransform(zoom, zoom);
        if (reveal < 1)
        {
            g.TranslateTransform(24 * (1 - reveal), 28 * (1 - reveal));
            g.ScaleTransform(reveal, reveal);
        }
        art.Draw(g, count, pose, still);
    }

    public override void Hide()
    {
        box = Badge = Rectangle.Empty;
        base.Hide();
    }

    public override void Dispose()
    {
        art.Dispose();
        base.Dispose();
    }
}
