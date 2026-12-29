using System.Numerics;

namespace Moss.Windows;

// Follow the length passing through the eyelet, in logical pixels. A held
// bulb swinging along an arc, winding back or simply sitting is silent.
internal sealed class ReelFoley
{
    float length, distance;
    double last, since, next;

    // The bulb's weight already extends the spring at rest. A pull from
    // the magnet can pay out beads before reaching that hanging length.
    static float Length(Vector2 center) =>
        Math.Max(PullCord.UnloadedLength, Vector2.Distance(center, PullCord.Outlet));

    public void Reset(Vector2 center, double now)
    {
        length = Length(center);
        distance = 0;
        last = since = next = now;
    }

    public float? PayOut(Vector2 center, double now)
    {
        double step = now - last;
        if (step is < 0 or > .15)
        {
            Reset(center, now);
            return null;
        }
        last = now;
        float current = Length(center);
        float advance = current - length;
        length = current;
        distance = PullCord.InMagnetRange(center) ? 0 : Math.Max(0, distance + advance);
        if (distance == 0) since = now;
        if (advance <= 0 || distance < BallChain.Pitch * 1.5f || now < next) return null;
        float speed = (float)(distance / Math.Max(1d / 240, now - since));
        next = now + .067;
        since = now;
        distance = 0;
        return speed;
    }
}
