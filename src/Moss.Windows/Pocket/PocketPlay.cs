using System.Numerics;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

// Trace the exposed sides of the pocket in screen pixels. If the window is
// against an edge, turn around at the ends of the path instead of cutting
// through the files or walking off the monitor.
internal sealed class PocketPlay
{
    readonly Vector2[] points = new Vector2[5];
    readonly float[] stops = new float[5];
    Rectangle panel, work;
    int count, direction;
    float scale, distance, rounding, clock, phase, heading, turn, tail, weight, air;
    bool entering;
    public bool Active { get; private set; }

    float Length => stops[count];
    bool Loop => count == 4;

    public void Reset() => Active = false;

    void Plan(Rectangle box, Rectangle area, float size, float dpi, Vector2 start)
    {
        panel = box;
        work = area;
        scale = size;
        float radius = 96 * scale, gap = radius + 9 * dpi;
        float left = Max(panel.Left - gap, work.Left + radius);
        float right = Min(panel.Right + gap, work.Right - radius);
        float top = Max(panel.Top - gap, work.Top + radius);
        float bottom = Min(panel.Bottom + gap, work.Bottom - radius);
        count = 0;
        if (left >= right || top >= bottom) return;

        Span<Vector2> corners = stackalloc Vector2[]
        {
            new(left, top), new(right, top), new(right, bottom), new(left, bottom)
        };
        Span<bool> clear = stackalloc bool[]
        {
            top <= panel.Top - gap, right >= panel.Right + gap,
            bottom >= panel.Bottom + gap, left <= panel.Left - gap
        };
        float nearest = float.PositiveInfinity;
        int first = 0;
        // Start at the nearest projection. Usually there is a complete
        // circuit, sometimes two disconnected strips on opposite sides.
        for (int i = 0; i < 4; i++)
        {
            if (!clear[i]) continue;
            var a = corners[i];
            var edge = corners[(i + 1) % 4] - a;
            float t = Math.Clamp(Vector2.Dot(start - a, edge) / edge.LengthSquared(), 0, 1);
            float d = Vector2.DistanceSquared(start, a + t * edge);
            if (d >= nearest) continue;
            nearest = d;
            distance = t * edge.Length();
            first = i;
        }
        if (!float.IsFinite(nearest)) return;
        for (int i = 0; i < 3 && clear[(first + 3) % 4]; i++)
        {
            int prior = (first + 3) % 4;
            distance += Vector2.Distance(corners[prior], corners[first]);
            first = prior;
        }
        points[0] = corners[first];
        while (count < 4 && clear[(first + count) % 4])
        {
            count++;
            points[count] = corners[(first + count) % 4];
            stops[count] = stops[count - 1] + Vector2.Distance(points[count - 1], points[count]);
        }
        direction = !Loop && distance > Length / 2 ? -1 : 1;
        rounding = Min(Length * .12f, Min(48 * dpi, .38f * radius));
        entering = true;
    }

    Vector2 At(float s)
    {
        if (Loop) s = s < 0 ? s + Length : s % Length;
        else s = Math.Clamp(s, 0, Length);
        int i = 1;
        while (i < count && s > stops[i]) i++;
        return Vector2.Lerp(points[i - 1], points[i], (s - stops[i - 1]) / (stops[i] - stops[i - 1]));
    }

    public FollowerFrame Step(Rectangle box, Rectangle area, float dpi, Preferences options,
        FollowerFrame last, float dt)
    {
        float size = options.Size * .01f * dpi;
        var feet = new Vector2(0, 42 * size);
        var center = last.Origin - feet;
        if (!Active)
        {
            clock = turn = tail = weight = air = 0;
            phase = last.Pose.Phase;
            heading = last.Pose.Heading;
        }
        if (!Active || work != area || scale != size || panel != box) Plan(box, area, size, dpi, center);
        Active = true;
        if (options.ReducedMotion || count == 0 || Length < 55 * dpi)
            return new(last.Origin, new Pose(Act.Sit, Heading: heading, Seated: 1, ReducedMotion: true), 0);

        var traits = Personality.For(options);
        dt = Math.Clamp(dt, 0, .065f);
        float step = dt * options.Tempo * .01f;
        clock += step;
        // Short dashes with an occasional pause to peer into the pocket.
        float beat = clock % 5.8f;
        float pause = Choreography.Ease((beat - 4.12f) / .35f) * Choreography.Ease((5.67f - beat) / .34f);
        float pace = 213 * dpi * traits.Speed * (1 + .17f * Sin(3.2f * clock) + .1f * Sin(5 * clock));
        float travel = pace * step * Choreography.Ease(clock / .32f) * (1 - pause);
        if (!entering)
        {
            distance += direction * travel;
            if (Loop) distance %= Length;
            else if (distance < 0 || distance > Length)
            {
                distance = Math.Clamp(distance, 0, Length);
                direction *= -1;
            }
        }
        // Symmetric samples round the corners, with a bounded inset. Avoid
        // averaging across the ends of an open run so the feet can brake.
        float cut = Loop ? rounding : Min(rounding, Min(distance, Length - distance));
        var goal = (At(distance - cut) + 2 * At(distance) + At(distance + cut)) * .25f;
        var delta = goal - center;
        float span = delta.Length();
        if (entering && span > travel + .001f) delta *= travel / span;
        else entering = false;

        var focus = new Vector2(box.Left + box.Width * .5f, box.Top + box.Height * .5f) - center;
        var steer = pause > .72f ? focus : delta;
        float error = steer.LengthSquared() < 1e-7f ? 0 : IEEERemainder(Atan2(steer.X, steer.Y) - heading, Tau);
        heading = IEEERemainder(heading + Math.Clamp(error, -10 * step, 10 * step), Tau);
        turn += (Math.Clamp(error, -1, 1) - turn) * (1 - Exp(-12 * step));
        tail += (turn - tail) * (1 - Exp(-6 * step));

        float speed = delta.Length() / (Max(dt, .0001f) * size);
        float stride = traits.LiveStride(speed);
        var track = delta / size;
        track.Y /= options.Sculpted ? Choreography.ModelDepth : .62f;
        bool flying = traits.Travel == TravelMode.Fly;
        // Keep wingbeats independent of ground distance through a bend.
        // Use the follower's takeoff and landing rates before folding to sit.
        air = flying ? Math.Clamp(air + (speed > 28 ? 5.4f : -4.2f) * dt, 0, 1) : 0;
        float beats = flying ? traits.Speed * (3.45f + .65f * Choreography.Ease(speed / 380)) * dt :
            Min(5.5f * dt, track.Length() / (2.36f * stride));
        phase = (phase + Tau * beats) % Tau;
        float lift = Choreography.Ease(air);
        weight += (Max(lift, Choreography.Ease(speed / 55)) - weight) * (1 - Exp(-17 * dt));
        Act act = weight < .08f && air == 0 ? Act.Sit : speed > 345 ? Act.Run : Act.Walk;
        var pose = new Pose(act, clock, 1, heading, phase, speed, turn, Gaze: .22f * Sin(clock * 4),
            Direction: Sin(heading) < 0 ? -1 : 1, Lift: lift, Travel: flying ? TravelMode.Fly : TravelMode.Ground,
            StrideDistance: stride, TravelWeight: weight, Seated: 1 - weight, Resting: 0) { TailTurn = tail };
        return new(last.Origin + delta, pose, 0);
    }
}
