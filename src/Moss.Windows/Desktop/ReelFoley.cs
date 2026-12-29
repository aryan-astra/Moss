using System.Numerics;

namespace Moss.Windows;

// Measure the chain passing through the eyelet or the carriage moving
// along the rail in logical pixels. An arc at constant length is silent.
internal sealed class ReelFoley
{
    float length, distance;
    double last, since, next;
    bool winding;

    // The bulb's weight already extends the spring at rest. A pull from
    // the magnet can pay out beads before reaching that hanging length.
    static float Length(Vector2 center) =>
        Math.Max(PullCord.UnloadedLength, Vector2.Distance(center, PullCord.Outlet));

    public void Reset(Vector2 center, double now)
        => Reset(Length(center), now);

    public void Reset(float position, double now)
    {
        length = position;
        distance = 0;
        last = since = next = now;
        winding = false;
    }

    public float? Pull(Vector2 center, double now)
    {
        if (PullCord.InMagnetRange(center))
        {
            Reset(center, now);
            return null;
        }
        return Move(Length(center), now);
    }

    // Only the first take-up is driven by the motor. Do not replay it for
    // the rebound, pendulum swing, or a mount moving under a free bulb.
    public void Release(Vector2 center, double now)
    {
        Reset(center, now);
        winding = length > PullCord.RestLength - PullCord.Outlet.Y + 8;
    }

    public float? Wind(Vector2 center, double now)
    {
        if (!winding) return null;
        float current = Length(center);
        float? speed = Move(current, now);
        if (current <= PullCord.RestLength - PullCord.Outlet.Y) winding = false;
        return speed is < 0 ? -speed : null;
    }

    public float? Slide(float position, double now) =>
        Move(position, now) is float speed ? Math.Abs(speed) : null;

    float? Move(float current, double now)
    {
        if (now - last is < 0 or > .15)
        {
            Reset(current, now);
            return null;
        }
        float advance = current - length;
        if (advance * distance < 0)
        {
            distance = 0;
            since = last;
        }
        last = now;
        length = current;
        distance += advance;
        if (distance == 0) since = now;
        if (advance == 0 || Math.Abs(distance) < BallChain.Pitch * 1.5f || now < next) return null;
        float speed = (float)(distance / Math.Max(1d / 240, now - since));
        next = now + .067;
        since = now;
        distance = 0;
        return speed;
    }
}
