using System.Drawing;
using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;

namespace Moss.Core;

/// <summary>A single trip between two ground contacts, in physical screen pixels.</summary>
public sealed class Excursion
{
    // Time is measured in seconds. Sample each leg analytically so a slow frame
    // can cross a takeoff or impact without losing the rest of its time.
    readonly record struct Leg(Act Action, Vector2 From, Vector2 To, float Duration,
        float Arc = 0, float Windup = 0);

    readonly List<Leg> legs = new(10);
    int index;
    double elapsed, clock;
    Vector2 end;
    float scale, heading, direction;
    bool reduced;
    public bool Arrived => index >= legs.Count;

    public static Vector2 Floor(Rectangle work, float scale, float fraction)
    {
        float side = Min(74 * scale, work.Width * .5f);
        float feet = Min(12 * scale, work.Height * .5f);
        return new(work.Left + side + (work.Width - 2 * side) * Math.Clamp(fraction, 0, 1),
            work.Bottom - feet);
    }

    public static Vector2 Corner(Rectangle work, float scale, Activity kind)
    {
        bool right = kind is Activity.TopRight or Activity.BottomRight;
        var point = Floor(work, scale, right ? 1 : 0);
        if (kind is Activity.TopLeft or Activity.TopRight)
            point.Y = Min(point.Y, work.Top + 132 * scale);
        return point;
    }

    public void Start(Vector2 start, Vector2 destination, float scale, bool reducedMotion, Rectangle work)
    {
        legs.Clear();
        index = 0;
        clock = elapsed = 0;
        end = destination;
        this.scale = scale = float.IsFinite(scale) && scale > 0 ? scale : 1;
        reduced = reducedMotion;
        Vector2 delta = destination - start;
        direction = delta.X < 0 ? -1 : 1;
        heading = Atan2(delta.X, .42f * delta.Y);
        float units = delta.Length() / scale;
        if (units < .01f) return;

        if (reduced || (units < 200 && Abs(delta.Y) < 10 * scale))
        {
            Ground(start, destination, reduced || units < 100 ? Act.Walk : Act.Run);
            return;
        }

        // Only take a run-up or land between hops on known support. A window
        // or a point out in the desktop gets a single uninterrupted leap.
        float floor = Floor(work, scale, 0).Y;
        float top = Corner(work, scale, Activity.TopLeft).Y;
        bool onFloor = Abs(start.Y - floor) < scale;
        bool toFloor = Abs(end.Y - floor) < scale;
        bool alongTop = Abs(start.Y - top) < scale && Abs(end.Y - top) < scale;
        float span = Abs(delta.X) / scale;
        Vector2 launch = start, landing = end;
        if (span > 430 && onFloor)
        {
            launch.X += direction * 96 * scale;
            Ground(start, launch, Act.Run);
        }
        if (span > 430 && toFloor)
            landing.X -= direction * 52 * scale;

        int count = (onFloor && toFloor) || alongTop
            ? Math.Clamp((int)Ceiling(span / 870), 1, 3) : 1;
        Vector2 from = launch;
        for (int i = 1; i <= count; i++)
        {
            var to = i == count ? landing : Vector2.Lerp(launch, landing, (float)i / count);
            Leap(from, to, work.Top + 114 * scale);
            from = to;
        }
        if (landing != end) Ground(landing, end, Act.Walk);
        legs.Add(new(Act.Idle, end, end, .16f));
    }

    private void Ground(Vector2 from, Vector2 to, Act gait)
    {
        float units = Vector2.Distance(from, to) / scale;
        float seconds = reduced ? Math.Clamp(units / 420, .28f, 2.4f)
            : Max(.22f, units / (gait == Act.Run ? 310 : 116));
        legs.Add(new(gait, from, to, seconds));
    }

    private void Leap(Vector2 from, Vector2 to, float ceiling)
    {
        float span = Abs(to.X - from.X) / scale;
        float higher = Min(from.Y, to.Y);
        float clearance = Min(Max(0, (higher - ceiling) / scale), Min(175, 46 + .2f * span));
        float rise = (from.Y - higher) / scale + clearance;
        float drop = (to.Y - higher) / scale + clearance;

        // With constant gravity, time to/from the apex is proportional to
        // sqrt(height). This coefficient keeps the same exact apex even when
        // a long, shallow jump needs more time to cross the screen.
        float roots = Sqrt(rise) + Sqrt(drop);
        float arc = roots * roots * scale;
        float flight = Max(roots * Sqrt(2f / 2300), span / 1220);
        flight = Math.Clamp(flight, .32f, 1.36f);
        float windup = .13f + .07f * Min(1, rise / 550);
        legs.Add(new(Act.Jump, from, to, windup + flight, arc, windup));

        float rebound = Min(7, .027f * drop);
        legs.Add(new(Act.Land, to, to, .23f + .01f * rebound, rebound * scale));
    }

    public FollowerFrame Step(float dt)
    {
        if (!float.IsFinite(dt) || dt < 0) dt = 0;
        clock += dt;
        elapsed += dt;
        while (!Arrived && elapsed >= legs[index].Duration)
            elapsed -= legs[index++].Duration;
        if (Arrived)
            return new(end, Animate(new(Act.Idle, (float)clock, ReducedMotion: reduced)), 0);

        Leg leg = legs[index];
        float time = (float)elapsed;
        float p = time / leg.Duration;
        float lift = 0, phase = 0, speed = 0;
        Vector2 point = leg.From;
        if (leg.Action == Act.Jump)
        {
            // The rig gathers its paws before the impulse, then extends to land.
            if (time < leg.Windup) p = .16f * time / leg.Windup;
            else
            {
                float t = (time - leg.Windup) / (leg.Duration - leg.Windup);
                p = .16f + .84f * t;
                lift = 4 * t * (1 - t);
                point = Vector2.Lerp(leg.From, leg.To, t);
                point.Y -= leg.Arc * t * (1 - t);
            }
        }
        else if (leg.Action == Act.Land)
        {
            // The feet stay planted through compression. Release only a small
            // fraction of impact energy before settling back onto the surface.
            float t = Math.Clamp((p - .31f) / .54f, 0, 1);
            point.Y -= leg.Arc * 4 * t * (1 - t);
        }
        else if (leg.Action is Act.Run or Act.Walk)
        {
            float units = Vector2.Distance(leg.From, leg.To) / scale;
            point = Vector2.Lerp(leg.From, leg.To, Ease(p));
            speed = units * 6 * p * (1 - p) / leg.Duration;
            float strides = units / Stride(leg.Action);
            if (reduced) strides = Min(strides, leg.Duration * 1.6f);
            phase = Tau * (strides * Ease(p) % 1);
        }

        // A full turn toward the viewer may need to begin during landing.
        // Ease peaks at 1.5, so allow enough time for at most 12 radians/s.
        float turnTime = Max(.18f, Abs(heading) * (reduced ? .25f : .125f));
        float remaining = leg.Duration - time;
        for (int i = index + 1; i < legs.Count && remaining < turnTime; ++i)
            remaining += legs[i].Duration;
        float face = Ease((float)clock / turnTime) * Ease(remaining / turnTime);
        var pose = new Pose(leg.Action, (float)clock, p, heading * face, phase, speed,
            Direction: direction, ReducedMotion: reduced, Lift: lift);
        return new(point, Animate(pose), 0);
    }
}
