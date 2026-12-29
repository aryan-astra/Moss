namespace Moss.Windows;

// Keep the invitation independent of the bag's animation and hit surface.
// Dwell uses physical pointer samples, not the pet's own idle movement.
internal sealed class PocketInvite
{
    const double Dwell = .78, Offer = 5.5, NewItem = 1.75, LeaveGrace = .58;
    Point stillAt;
    double since = -1, until, grace, quietUntil, awaySince = -1;
    bool offered, pending, rearm;

    internal bool Visible { get; private set; }
    internal bool Holding { get; private set; }

    internal void Announce() => pending = true;

    internal void Dismiss()
    {
        Holding = Visible = offered = pending = false;
        since = awaySince = -1;
        until = grace = 0;
        rearm = true;
    }

    internal void Step(double now, Point point, Rectangle pet, Rectangle badge, float dpi,
        bool available, bool onPet, bool interacting)
    {
        Holding = false;
        if (interacting)
        {
            quietUntil = now + 1.2;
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
        if (pending)
        {
            pending = offered = false;
            Visible = rearm = true;
            until = now + NewItem;
            grace = 0;
            since = -1;
        }

        int pad = (int)Math.Ceiling(12 * dpi);
        bool nearBadge = !badge.IsEmpty && Rectangle.Inflate(badge, pad, pad).Contains(point);
        if (Visible)
        {
            // Aiming from the cheek to the envelope crosses a strip of empty
            // desktop. Hold position across that gap without capturing it.
            if (!offered && nearBadge)
            {
                offered = true;
                until = now + Offer;
            }
            if (offered && (nearBadge || Rectangle.Inflate(pet, pad, pad).Contains(point)))
                grace = now + LeaveGrace;
            if (now >= until || offered && now >= grace)
                Dismiss();
            else Holding = offered;
            return;
        }
        if (!onPet)
        {
            since = -1;
            if (awaySince < 0) awaySince = now;
            if (now - awaySince >= .22) rearm = false;
            return;
        }
        awaySince = -1;
        if (rearm || now < quietUntil) return;
        int tolerance = (int)Math.Ceiling(3 * dpi);
        if (since < 0 || Math.Abs(point.X - stillAt.X) > tolerance || Math.Abs(point.Y - stillAt.Y) > tolerance)
        {
            stillAt = point;
            since = now;
        }
        // Affection already gives a moving hand a brief chance to stroke.
        // Only brace for a deliberate pause. A real pat wins immediately.
        Holding = now - since >= .17;
        if (now - since < Dwell) return;
        Visible = offered = rearm = true;
        until = now + Offer;
        grace = now + LeaveGrace;
    }
}
