namespace Moss.Windows;

// Keep the invitation independent of the bag's animation and hit surface.
internal sealed class PocketInvite
{
    const double Offer = 5.5, NewItem = 1.75, LeaveGrace = .58;
    double until, grace, appeared;
    bool pending;

    internal bool Visible { get; private set; }
    internal bool Holding { get; private set; }

    // Animate the drawing only. The native hit target is full-sized throughout.
    internal float ScaleAt(double now)
    {
        if (!Visible) return 1;
        float t = (float)Math.Clamp(Math.Min((now - appeared) / .15, (until - now) / .11), 0, 1);
        float u = 1 - t;
        return 1 - .42f * u * u * (3 - 2 * u);
    }

    internal void Announce() => pending = true;

    internal void Dismiss()
    {
        Holding = Visible = pending = false;
        until = grace = 0;
    }

    internal void Step(double now, Point point, Rectangle pet, Rectangle badge, float dpi,
        bool available, bool reveal, bool interacting)
    {
        if (interacting)
        {
            Dismiss();
            return;
        }
        if (!available || pet.IsEmpty)
        {
            // Hold a screenshot announcement until the pet can actually show it.
            bool queued = pending;
            Dismiss();
            pending = queued;
            return;
        }
        if (reveal || pending)
        {
            if (!Visible) appeared = now;
            Visible = true;
            pending = false;
            if (reveal)
            {
                // A click buys the entire trip to the envelope, even across
                // empty desktop or after the pointer has already moved on.
                Holding = true;
                until = now + Offer;
                grace = 0;
            }
            else until = Math.Max(until, now + NewItem);
        }
        if (!Visible) return;

        // A new-item announcement follows the pet until approached. Give
        // the hand a little room to overshoot this small target.
        int pad = (int)Math.Ceiling(12 * dpi);
        bool nearBadge = !badge.IsEmpty && Rectangle.Inflate(badge, pad, pad).Contains(point);
        if (!Holding && nearBadge)
        {
            Holding = true;
            until = now + Offer;
            grace = now + LeaveGrace;
        }
        else if (grace > 0 && (nearBadge || Rectangle.Inflate(pet, pad, pad).Contains(point)))
            grace = now + LeaveGrace;
        if (now >= until || grace > 0 && now >= grace) Dismiss();
    }
}
