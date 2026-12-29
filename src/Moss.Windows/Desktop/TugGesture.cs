using System.Numerics;

namespace Moss.Windows;

// Compare two equal periods of real hand motion in logical pixels. A long
// smooth pull can be fast, but its speed changes little from one to the next.
// Sampling fixed times also keeps a 30 Hz display and a 240 Hz one in sync.
internal sealed class TugGesture
{
    const double Window = .060;
    readonly record struct Sample(double Time, Vector2 Point);
    readonly Sample[] history = new Sample[128]; // two windows at up to 1000 Hz
    int last, count;
    double expires;
    float peak;
    bool surging;

    public void Begin(Vector2 point)
    {
        last = 0;
        count = 1;
        history[0] = new(0, point);
        expires = -1;
        surging = false;
    }

    public bool Step(Vector2 point, float dt, bool release)
    {
        if (dt <= 0) return release && history[last].Time <= expires;
        if (dt > 2 * Window || !float.IsFinite(dt))
        {
            Begin(point);
            return false;
        }
        double now = history[last].Time + dt;
        last = (last + 1) % history.Length;
        count = Math.Min(count + 1, history.Length);
        history[last] = new(now, point);

        var middle = At(now - Window);
        var stroke = point - middle;
        float previous = middle.Y - At(now - 2 * Window).Y;
        float gain = stroke.Y - Math.Max(0, previous);
        // A fast sweep can start hard too. Listen for a short accent:
        // a decisive acceleration followed promptly by braking or release.
        // A sustained acceleration cannot keep extending its own deadline.
        if (gain < 12) surging = false;
        if (!surging && gain >= 27 && stroke.Y >= 40 && stroke.Y >= .55f * Math.Abs(stroke.X))
        {
            expires = now + .125;
            peak = stroke.Y;
            surging = true;
        }
        if (now > expires) return false;
        peak = Math.Max(peak, stroke.Y);
        return release || stroke.Y <= peak * .55f;
    }

    Vector2 At(double time)
    {
        int i = last;
        for (int n = 1; n < count; ++n)
        {
            Sample after = history[i];
            i = i == 0 ? history.Length - 1 : i - 1;
            Sample before = history[i];
            if (time >= before.Time)
                return Vector2.Lerp(before.Point, after.Point, (float)((time - before.Time) / (after.Time - before.Time)));
        }
        return history[i].Point;
    }
}
