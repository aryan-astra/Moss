using System.Drawing;
using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;

namespace Moss.Core;

/// <summary>A trip between two physical screen contacts, planned in model units.</summary>
public sealed class Excursion
{
    readonly record struct Ledge(float Wall, float Top, float Bottom, float Lip, int Side);
    readonly record struct Leg(Act Action, Vector2 From, Vector2 To, float Duration,
        float Face, TravelMode Mode = TravelMode.Ground, float Arc = 0, float Windup = 0);

    readonly List<Leg> legs = [];
    int index;
    double elapsed, clock;
    Vector2 end, offset;
    float scale;
    bool reduced;
    Personality traits;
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

    public void Start(Vector2 start, Vector2 destination, float scale, bool reducedMotion, Rectangle work,
        Species pet = Species.Cat, IReadOnlyList<Rectangle>? surfaces = null)
    {
        legs.Clear();
        index = 0;
        clock = elapsed = 0;
        end = destination;
        this.scale = scale = float.IsFinite(scale) && scale > 0 ? scale : 1;
        offset = new(work.Left, work.Top);
        reduced = reducedMotion;
        traits = Personality.For(pet);
        Vector2 a = (start - offset) / scale, b = (end - offset) / scale;
        float distance = Vector2.Distance(a, b);
        if (distance < .01f) return;

        if (reduced)
        {
            legs.Add(new(Act.Walk, a, b, Math.Clamp(distance / 420, .28f, 2.4f), 0));
            return;
        }
        if (traits.Travel == TravelMode.Fly && (distance > 95 || Abs(a.Y - b.Y) > 14))
        {
            Cruise(a, b, TravelMode.Fly, Sign(b.X - a.X));
            Land(b, 2);
        }
        else if (Abs(a.Y - b.Y) < 14) Across(a, b);
        else Route(a, b, work.Width / scale, surfaces);

        // Turn back to the viewer after the paws have settled.
        legs.Add(new(Act.Idle, b, b, .2f, 0));
    }

    // Plan from low to high in both directions. Reversing the contacts, rather
    // than playing the animation backwards, preserves each landing and push-off.
    void Route(Vector2 a, Vector2 b, float width, IReadOnlyList<Rectangle>? surfaces)
    {
        bool down = a.Y < b.Y;
        float contact = traits.Travel == TravelMode.Grip ? 33 : 42;
        var (low, high) = down ? (b, a) : (a, b);
        var shelves = new List<Ledge>();
        Ledge? target = null;
        if (surfaces != null)
        {
            foreach (var rect in surfaces)
            {
                float left = (rect.Left - offset.X) / scale, right = (rect.Right - offset.X) / scale;
                float top = (rect.Top - offset.Y) / scale - 6, bottom = (rect.Bottom - offset.Y) / scale;
                if (right - left < 106 || bottom < top + 16 || top < 120) continue;
                bool destination = Abs(top - high.Y) <= 1 && high.X >= left && high.X <= right;
                Add(new(left - contact, top, bottom, left + 52, 1));
                Add(new(right + contact, top, bottom, right - 52, -1));

                void Add(Ledge ledge)
                {
                    if (ledge.Wall < contact || ledge.Wall > width - contact) return;
                    if (destination)
                    {
                        if (target == null || Abs(low.X - ledge.Wall) < Abs(low.X - target.Value.Wall))
                            target = ledge;
                    }
                    else if (top >= high.Y + 75 && top <= low.Y - 65) shelves.Add(ledge);
                }
            }
        }

        // Use exposed intermediate shelves that are within reach and close to
        // the intended path. Never weave through a pile of overlapping windows.
        List<Ledge> route = [];
        Vector2 cursor = low;
        for (int n = 0; n < 2; n++)
        {
            Ledge? next = null;
            float best = float.PositiveInfinity;
            foreach (var shelf in shelves)
            {
                if (shelf.Top > cursor.Y - 65 || shelf.Bottom < cursor.Y - traits.Leap) continue;
                float detour = Abs(shelf.Wall - cursor.X) + Abs(shelf.Lip - high.X) - Abs(high.X - cursor.X);
                if (detour > 275) continue;
                float cost = detour + .35f * Abs(shelf.Wall - cursor.X) + .18f * (cursor.Y - shelf.Top);
                if (cost < best) (best, next) = (cost, shelf);
            }
            if (next is not Ledge step) break;
            route.Add(step);
            cursor = new(step.Lip, step.Top);
        }

        if (target is Ledge window) route.Add(window);
        else if (cursor.Y - high.Y > traits.Leap * .8f)
        {
            // A corner uses the monitor frame. An arbitrary starting point
            // (such as the pointer) has no guaranteed platform underneath it.
            bool left = high.X <= width * .5f;
            float wall = high.Y <= 134 && width >= 148 ? (left ? contact : width - contact) : high.X;
            float lip = high.Y <= 134 && width >= 148 ? (left ? 74 : width - 74) : high.X;
            route.Add(new(wall, high.Y, cursor.Y, lip, left ? -1 : 1));
        }

        if (down) route.Reverse();
        cursor = a;
        for (int i = 0; i < route.Count; i++)
        {
            var ledge = route[i];
            float below = down ? (i + 1 < route.Count ? route[i + 1].Top : low.Y) : cursor.Y;
            float crest = Min(traits.Leap * .55f, below - ledge.Top);
            Vector2 lip = new(ledge.Lip, ledge.Top);
            Vector2 grip = new(ledge.Wall, ledge.Top + crest);
            Vector2 foot = new(ledge.Wall, below);
            if (down)
            {
                Approach(cursor, lip);
                Spring(lip, grip, ledge.Side);
                Wall(grip, foot, ledge.Side);
                cursor = foot;
            }
            else
            {
                Across(cursor, foot);
                Wall(foot, grip, ledge.Side);
                Spring(grip, lip, ledge.Side);
                cursor = lip;
            }
        }
        Approach(cursor, b);
    }

    void Approach(Vector2 a, Vector2 b)
    {
        if (Abs(a.Y - b.Y) > 14)
        {
            float x = b.X + Math.Clamp(a.X - b.X, -105, 105);
            Across(a, new(x, a.Y));
            Spring(new(x, a.Y), b);
        }
        else Across(a, b);
    }

    void Across(Vector2 a, Vector2 b)
    {
        float distance = Vector2.Distance(a, b);
        if (distance < .01f) return;
        if (traits.Travel == TravelMode.Hop && distance > 60)
            Springs(a, b, 1.72f * traits.Leap);
        else
            Cruise(a, b, TravelMode.Ground, Sign(b.X - a.X));
    }

    void Wall(Vector2 a, Vector2 b, int side)
    {
        if (Abs(a.Y - b.Y) < .01f) return;
        if (traits.Travel == TravelMode.Hop) Springs(a, b, .83f * traits.Leap, side);
        else
        {
            Cruise(a, b, traits.Travel, side);
            if (a.Y < b.Y) Land(b, 1.5f);
        }
    }

    void Cruise(Vector2 a, Vector2 b, TravelMode mode, int side)
    {
        float length = Vector2.Distance(a, b);
        float speed = traits.Speed * (mode switch
        {
            TravelMode.Fly => 427,
            TravelMode.Climb => 298,
            TravelMode.Scramble => 273,
            TravelMode.Grip => 163,
            _ => length < 110 ? 138 : 369
        });
        float time = length / speed;
        var action = mode == TravelMode.Fly || mode == TravelMode.Ground && length >= 110 ? Act.Run : Act.Walk;
        Add(new(action, a, b, Max(.2f, time + Min(time, .15f)), side * 1.32f, mode));
    }

    void Springs(Vector2 a, Vector2 b, float reach, int wall = 0)
    {
        int count = (int)Ceiling(Vector2.Distance(a, b) / reach);
        Vector2 from = a;
        for (int i = 1; i <= count; ++i)
        {
            Vector2 to = i == count ? b : Vector2.Lerp(a, b, (float)i / count);
            Spring(from, to, wall);
            from = to;
        }
    }

    void Spring(Vector2 a, Vector2 b, int wall = 0)
    {
        // The ascent plus clearance can never exceed the species' leap height.
        // Solve the parabola from its two endpoints and its chosen apex.
        float height = Abs(a.Y - b.Y);
        float room = Max(0, Min(a.Y, b.Y) - 114);
        float clearance = Min(room, Min(Max(0, traits.Leap - height), 18 + .17f * Abs(a.X - b.X)));
        float roots = Sqrt(height + clearance) + Sqrt(clearance);
        float flight = Max(.23f, roots * Sqrt(2f / 2180)) / traits.Speed;
        float windup = .095f / traits.Speed;
        float face = wall != 0 ? wall : Sign(b.X - a.X);
        var mode = traits.Travel == TravelMode.Hop ? TravelMode.Hop : TravelMode.Ground;
        Add(new(Act.Jump, a, b, windup + flight, face * 1.32f, mode, roots * roots, windup));
        Land(b, Min(4, .045f * (clearance + Max(0, b.Y - a.Y))));
    }

    void Land(Vector2 at, float rebound) =>
        legs.Add(new(Act.Land, at, at, .18f / traits.Speed, legs[^1].Face, Arc: rebound));

    void Add(Leg leg)
    {
        if (legs.Count > 0 && leg.Face * legs[^1].Face < 0)
            legs.Add(new(Act.Idle, leg.From, leg.From, .34f, leg.Face));
        legs.Add(leg);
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
        float time = (float)elapsed, p = time / leg.Duration;
        float lift = 0, phase = 0, speed = 0;
        Vector2 point = leg.From;
        int side = Sign(leg.Face);
        if (leg.Action == Act.Jump)
        {
            if (time < leg.Windup) p = .16f * time / leg.Windup;
            else
            {
                float flight = leg.Duration - leg.Windup;
                float t = (time - leg.Windup) / flight;
                p = .16f + .84f * t;
                lift = 4 * t * (1 - t);
                point = Vector2.Lerp(leg.From, leg.To, t);
                point.Y -= leg.Arc * t * (1 - t);
                if (leg.Mode == TravelMode.Hop && leg.From.X == leg.To.X)
                    point.X -= side * 18 * lift;
                speed = Vector2.Distance(leg.From, leg.To) / flight;
                phase = Tau * t;
            }
        }
        else if (leg.Action == Act.Land)
        {
            float t = Math.Clamp((p - .31f) / .54f, 0, 1);
            point.Y -= leg.Arc * 4 * t * (1 - t);
        }
        else if (leg.Action is Act.Run or Act.Walk)
        {
            // Accelerate briefly, cruise, then brake. Integrate distance exactly
            // so paw contacts and wingbeats do not depend on the refresh rate.
            float ramp = Min(.15f, leg.Duration / 2);
            float edge = Min(time, leg.Duration - time);
            float u = (edge < ramp ? edge * edge / (2 * ramp) : edge - ramp / 2) / (leg.Duration - ramp);
            if (p > .5f) u = 1 - u;
            point = Vector2.Lerp(leg.From, leg.To, u);
            float length = Vector2.Distance(leg.From, leg.To);
            speed = length * Min(1, edge / ramp) / (leg.Duration - ramp);
            lift = leg.Mode == TravelMode.Ground ? 0 : Ease(edge / .12f);
            if (leg.Mode == TravelMode.Fly)
            {
                phase = Tau * (time * 4.4f * traits.Speed % 1);
                float rise = 4 * u * (1 - u) * Min(58, length * .18f) + (2 - 2 * Cos(phase)) * lift;
                point.Y -= Min(rise, Max(0, point.Y - 122));
            }
            else if (leg.Mode != TravelMode.Ground)
            {
                // Use the same stroke length as the rig's planted suction cups.
                float stride = leg.Mode == TravelMode.Grip ? 53 : 72;
                phase = Tau * ((leg.From.Y - point.Y) / stride % 1);
                if (phase < 0) phase += Tau;
            }
            else
            {
                float cycles = length / Stride(leg.Action);
                if (reduced) cycles = Min(cycles, leg.Duration * 1.6f);
                phase = Tau * (cycles * u % 1);
            }
        }
        float prior = index == 0 ? 0 : legs[index - 1].Face;
        float turn = Max(.16f, Abs(leg.Face - prior) / 8);
        float heading = prior + (leg.Face - prior) * Ease(time / turn);
        var pose = new Pose(leg.Action, (float)clock, p, heading, phase, speed,
            Direction: side == 0 ? 1 : side, ReducedMotion: reduced, Lift: lift, Travel: leg.Mode);
        return new(offset + point * scale, Animate(pose), 0);
    }
}
