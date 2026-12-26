using Moss.Core;

namespace Moss.Windows;

// Follow physical input while the game clock is paused for a hover.
// The media panel has its own hit area, separated from the ears by a few pixels.
internal sealed class Listening
{
    double lastPlaying = double.NegativeInfinity, entered, leaveAt, pinnedUntil;
    float envelope;
    bool requested;
    string? lastSource;
    public bool Wearing { get; private set; }
    public bool Holding { get; private set; }
    public bool Open { get; private set; }
    public float Beat { get; private set; }
    public Rectangle Target { get; private set; }
    public Rectangle Anchor { get; private set; }

    public void ShowFromTray() => requested = true;

    public void Dismiss()
    {
        Holding = Open = requested = false;
        Target = Anchor = Rectangle.Empty;
        pinnedUntil = leaveAt = 0;
    }

    public void Reset()
    {
        Dismiss();
        lastPlaying = double.NegativeInfinity;
        lastSource = null;
        Wearing = false;
        Beat = envelope = 0;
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
        bool controls = media.CanToggle || media.CanPrevious || media.CanNext;
        Wearing = media.Playing || controls && (now - lastPlaying < 8 || Open || requested);
        if (!Wearing)
        {
            Reset();
            return;
        }
        float level = float.IsFinite(media.Level) ? Math.Clamp(media.Level, 0, 1) : 0;
        float blend = 1 - MathF.Exp(-dt * (level > envelope ? 23 : 5));
        envelope += (MathF.Sqrt(level) - envelope) * blend;
        // A quiet sway is enough when a player exposes transport but no meter.
        float sway = .5f + .5f * MathF.Sin((float)(now % 60) * MathF.Tau * 1.6f);
        Beat = quiet || !media.Playing ? 0 : .32f * sway + envelope * (.40f + .28f * sway);

        var point = new Point((int)input.Position.X, (int)input.Position.Y);
        bool overCard = !panel.IsEmpty && panel.Contains(point);
        bool down = input.Pressed != Buttons.None;
        if (requested && !pet.IsEmpty)
        {
            requested = false;
            Holding = Open = true;
            Target = phones;
            Anchor = pet;
            entered = now;
            pinnedUntil = now + 6;
        }
        bool overEars = !phones.IsEmpty && phones.Contains(point);
        if (!Holding)
        {
            // Never intercept a drag that began in a different application.
            if (!overEars || input.Held != Buttons.None && !down || input.Wheel != 0) return;
            Holding = true;
            entered = now;
            Anchor = pet;
            Target = phones;
        }
        var tolerance = Target;
        int margin = (int)Math.Ceiling(4 * dpi);
        if (!tolerance.IsEmpty) tolerance.Inflate(margin, margin);
        // Before opening, require a visible earcup or band. Once open,
        // allow the hand to cross the pet on the way to the player.
        bool onPet = overEars || Open && (Anchor.Contains(point) ||
            !tolerance.IsEmpty && tolerance.Contains(point));
        if (down && onPet && !overCard) pinnedUntil = now + 6;
        if (overCard || onPet)
        {
            if (onPet && (down || now - entered >= .18)) Open = true;
            leaveAt = now + (Open ? .44 : .08);
        }
        else if (down || input.Wheel != 0 || now > Math.Max(leaveAt, pinnedUntil)) Dismiss();
    }
}
