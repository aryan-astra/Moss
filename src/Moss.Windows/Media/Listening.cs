using Moss.Core;

namespace Moss.Windows;

// The player pauses the follower only after an explicit request. Its input
// and the pet's response to sound still run on the desktop clock.
internal sealed class Listening
{
    double lastPlaying = double.NegativeInfinity, leaveAt, pinnedUntil;
    float envelope, baseline;
    bool requested;
    string? lastSource;
    public bool Wearing { get; private set; }
    public bool Interactive { get; private set; }
    public bool Holding => Open;
    public bool Open { get; private set; }
    public float Beat { get; private set; }
    public Rectangle Anchor { get; private set; }

    public void ShowFromTray() => requested = true;

    public void Dismiss()
    {
        Open = requested = false;
        Anchor = Rectangle.Empty;
        pinnedUntil = leaveAt = 0;
    }

    public void Reset()
    {
        Dismiss();
        lastPlaying = double.NegativeInfinity;
        lastSource = null;
        Wearing = Interactive = false;
        Beat = envelope = baseline = 0;
    }

    public void Update(MediaSnapshot media, PointerSample input, Rectangle phones, Rectangle pet,
        Rectangle panel, float dpi, double now, float dt, bool quiet)
    {
        if (lastSource != null && media.Source != lastSource && !requested)
        {
            // Never leave an unrelated paused session under an open card.
            Reset();
        }
        lastSource = media.Source;
        if (media.Playing) lastPlaying = now;
        // Keep Resume reachable after the user pauses from the card.
        bool available = media.HasPlayer;
        Wearing = media.Playing || available && (Open || requested || media.HasControls && now - lastPlaying < 8);
        Interactive = Wearing && available;
        if (!Wearing)
        {
            Reset();
            return;
        }
        // Settle from the last nod on pause. Accessibility and shutdown
        // still stop the motion immediately.
        Respond(media, dt, quiet || now - lastPlaying > .45);
        if (!Interactive)
        {
            Dismiss();
            return;
        }

        var point = new Point((int)input.Position.X, (int)input.Position.Y);
        bool overCard = !panel.IsEmpty && panel.Contains(point);
        // DirectPlay passes the mask bounds only for a visible headset hit,
        // excluding drags from other apps and presses on the cheek or a toy.
        bool click = !overCard && (input.Pressed & Buttons.Left) != 0 && input.Wheel == 0 &&
            !phones.IsEmpty && phones.Contains(point);
        if (click && Open && !requested)
        {
            Dismiss();
            return;
        }
        if ((requested || click) && !pet.IsEmpty)
        {
            requested = false;
            Open = true;
            Anchor = pet;
            pinnedUntil = now + 6;
            return;
        }
        if (!Open) return;
        if (!overCard && (input.Pressed != Buttons.None || input.Wheel != 0))
        {
            Dismiss();
            return;
        }
        int gap = (int)Math.Ceiling(6 * dpi);
        if (overCard || Rectangle.Inflate(Anchor, gap, gap).Contains(point)) leaveAt = now + .44;
        else if (now > Math.Max(leaveAt, pinnedUntil)) Dismiss();
    }

    private void Respond(MediaSnapshot media, float dt, bool quiet)
    {
        if (quiet)
        {
            Beat = envelope = baseline = 0;
            return;
        }
        // The meter is already compressed. A quick envelope against the
        // longer local average accents rises and relaxes on sustained sound.
        float level = media.Playing && float.IsFinite(media.Level) ? Math.Clamp(media.Level, 0, 1) : 0;
        envelope += (level - envelope) * (1 - MathF.Exp(-dt * (level > envelope ? 25 : 8)));
        baseline += (level - baseline) * (1 - MathF.Exp(-dt * 3.4f));
        float accent = Math.Max(0, envelope - baseline);
        float target = Math.Min(1, .21f * envelope + 1.85f * accent);
        Beat += (target - Beat) * (1 - MathF.Exp(-dt * (target > Beat ? 30 : 9)));
    }
}
