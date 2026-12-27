using System.Drawing;
using System.Numerics;
using static Moss.Core.Choreography;
using static System.MathF;

namespace Moss.Core;

/// <summary>A trip between two physical screen contacts, planned in model units.</summary>
public sealed class Excursion
{
    const float TopInset = 132;
    readonly record struct Hold(int Until, Vector2 From, Vector2 To, int Side = 0, Vector2 Wall = default);
    readonly record struct Leg(Act Action, Vector2 From, Vector2 To, float Duration,
        float Face, TravelMode Mode = TravelMode.Ground, float Arc = 0, float Windup = 0,
        bool Falling = false, float DrawingStride = 0);

    readonly List<Leg> legs = [];
    readonly List<Hold> holds = [];
    int index;
    double elapsed, clock;
    Vector2 end, offset;
    float scale, initialHeading;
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
            point.Y = Min(point.Y, work.Top + TopInset * scale);
        return point;
    }

    public void Start(Vector2 start, Vector2 destination, float scale, bool reducedMotion, Rectangle work,
        Species pet = Species.Cat, IReadOnlyList<Rectangle>? surfaces = null) =>
        Start(start, destination, scale, reducedMotion, work, Personality.For(pet), WindowSurface.Wrap(surfaces));

    internal void Start(Vector2 start, Vector2 destination, float scale, bool reducedMotion, Rectangle work,
        Personality personality, IReadOnlyList<WindowSurface> surfaces, bool slipping = false)
    {
        float heading = slipping ? Step(0).Pose.Heading : 0;
        legs.Clear();
        holds.Clear();
        index = 0;
        clock = elapsed = 0;
        end = destination;
        this.scale = scale = float.IsFinite(scale) && scale > 0 ? scale : 1;
        offset = new(work.Left, work.Top);
        reduced = reducedMotion;
        traits = personality;
        initialHeading = heading;
        Vector2 a = (start - offset) / scale, b = (end - offset) / scale;
        float distance = Vector2.Distance(a, b);
        if (distance < .01f) return;

        if (reduced)
        {
            legs.Add(new(Act.Walk, a, b, Math.Clamp(distance / 420, .28f, 2.4f), 0));
            return;
        }
        if (slipping) Drop(a, b, heading);
        else if (traits.Travel == TravelMode.Fly && (distance > 95 || Abs(a.Y - b.Y) > 14 ||
            surfaces.Any(s => s.Supports(destination, scale) && !s.Supports(start, scale))))
        {
            Cruise(a, b, TravelMode.Fly, Sign(b.X - a.X));
            Land(b, 2);
        }
        else if (WindowRoute.Plan(start, destination, work, scale, traits, surfaces) is { } route)
            Traverse(a, b, route, surfaces);
        else if (Abs(a.Y - b.Y) < 14) Across(a, b);
        else Desktop(a, b, work.Width / scale);

        // Turn back to the viewer after the paws have settled.
        legs.Add(new(Act.Idle, b, b, legs.Count == 0 ? .2f : Max(.2f, Abs(legs[^1].Face) / 8), 0));
    }

    internal bool WatchingWindows => holds.Count > 0 && index < holds[^1].Until;

    internal bool Supported(IReadOnlyList<WindowSurface> surfaces)
    {
        foreach (var hold in holds)
        {
            if (index >= hold.Until) continue;
            bool found = false;
            foreach (var surface in surfaces)
            {
                if (!surface.Supports(hold.From, scale) || !surface.Supports(hold.To, scale)) continue;
                if (hold.Side != 0)
                {
                    var edge = surface.Bounds;
                    int depth = hold.Side > 0 ? surface.LeftDepth : surface.RightDepth;
                    float x = hold.Side > 0 ? edge.Left : edge.Right;
                    if (Abs(x - hold.Wall.X) >= .5f || depth == 0 || edge.Top + depth < hold.Wall.Y - .01f) continue;
                }
                found = true;
                break;
            }
            if (!found) return false;
        }
        return true;
    }

    void Traverse(Vector2 a, Vector2 b, WindowRoute route, IReadOnlyList<WindowSurface> surfaces)
    {
        Vector2 cursor = a;
        if (!route.Down && Vector2.DistanceSquared(a, route.Base) > .001f)
        {
            Drop(a, route.Base, 0);
            cursor = route.Base;
        }
        foreach (var step in route.Steps)
        {
            var (launch, foot, grip, lip, side) = step;
            WalkTo(route.Down ? lip : launch);
            if (side == 0) Spring(cursor, route.Down ? launch : lip);
            else
            {
                if (route.Down)
                {
                    Spring(lip, grip, side, latch: grip != foot);
                    Wall(grip, foot, side, landing: foot == launch);
                    if (foot != launch) Spring(foot, launch);
                }
                else
                {
                    if (launch != foot) Spring(launch, foot, side, latch: grip != foot);
                    Wall(foot, grip, side);
                    Spring(grip, lip, side);
                }
                var edge = new Vector2(lip.X - side * WindowSurface.Half, foot.Y);
                holds.Add(new(legs.Count, Physical(lip), Physical(lip), side, Physical(edge)));
            }
            cursor = route.Down ? launch : lip;
        }
        WalkTo(b);

        Vector2 Physical(Vector2 point) => offset + point * scale;

        void WalkTo(Vector2 target)
        {
            Across(cursor, target);
            if (surfaces.Any(s => s.Supports(Physical(cursor), scale) && s.Supports(Physical(target), scale)))
                holds.Add(new(legs.Count, Physical(cursor), Physical(target)));
            cursor = target;
        }
    }

    // Only a trip to or from the top frame uses a screen wall. A pointer,
    // doorway or arbitrary desktop position supplies no vertical support.
    void Desktop(Vector2 a, Vector2 b, float width)
    {
        bool down = a.Y < b.Y;
        float contact = traits.Travel == TravelMode.Grip ? 33 : 42;
        var (low, high) = down ? (b, a) : (a, b);
        if (traits.Travel is TravelMode.Ground or TravelMode.Fly ||
            Abs(high.Y - TopInset) > .01f || width < 148)
        {
            Cruise(a, b, TravelMode.Ground, Sign(b.X - a.X));
            return;
        }
        if (low.Y - high.Y <= traits.Leap * .8f)
        {
            Approach(a, b);
            return;
        }
        bool left = high.X <= width * .5f;
        float wall = left ? contact : width - contact;
        int side = left ? -1 : 1;
        Vector2 lip = new(left ? 74 : width - 74, high.Y);
        Vector2 grip = new(wall, high.Y + traits.Leap * .55f);
        Vector2 foot = new(wall, low.Y);
        if (down)
        {
            Across(a, lip);
            Spring(lip, grip, side, latch: true);
            Wall(grip, foot, side);
            Across(foot, b);
        }
        else
        {
            Across(a, foot);
            Wall(foot, grip, side);
            Spring(grip, lip, side);
            Across(lip, b);
        }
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

    void Wall(Vector2 a, Vector2 b, int side, bool landing = true)
    {
        if (Abs(a.Y - b.Y) < .01f) return;
        if (traits.Travel == TravelMode.Hop) Springs(a, b, .83f * traits.Leap, side);
        else
        {
            Cruise(a, b, traits.Travel, side);
            if (a.Y < b.Y && landing) Land(b, 1.5f);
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
        float heading = mode == TravelMode.Ground ? Atan2(b.X - a.X, b.Y - a.Y) : side * 1.32f;
        float duration = Max(Max(.2f, Abs(heading) / 8), time + Min(time, .15f));
        float stride = mode == TravelMode.Ground ? traits.LiveStride(length / (duration - Min(.15f, duration / 2))) : 0;
        Add(new(action, a, b, duration, heading, mode, DrawingStride: stride));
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

    const float Gravity = 2180, Terminal = 720;

    void Drop(Vector2 a, Vector2 b, float heading)
    {
        // The pointer can start in the narrow margin below the floor.
        if (a.Y >= b.Y)
        {
            Cruise(a, b, TravelMode.Ground, Sign(b.X - a.X));
            return;
        }
        float height = b.Y - a.Y;
        bool flying = traits.Travel == TravelMode.Fly;
        float coast = Terminal * Terminal / (2 * Gravity);
        float duration = flying ? .2f + height / (380 * traits.Speed) :
            height <= coast ? Sqrt(2 * height / Gravity) : Terminal / Gravity + (height - coast) / Terminal;
        // No takeoff or windup. Birds catch themselves on a downstroke,
        // other companions tuck until reaching the first safe landing.
        legs.Add(new(flying ? Act.Run : Act.Jump, a, b, Max(.13f, duration), heading,
            flying ? TravelMode.Fly : TravelMode.Ground, Falling: true));
        Land(b, flying ? 1 : Min(4, Sqrt(height) * .33f));
    }

    void Spring(Vector2 a, Vector2 b, int wall = 0, bool latch = false)
    {
        // The ascent plus clearance can never exceed the species' leap height.
        // Solve the parabola from its two endpoints and its chosen apex.
        float height = Abs(a.Y - b.Y);
        float room = Max(0, Min(a.Y, b.Y) - 114);
        float clearance = Min(room, Min(Max(0, traits.Leap - height), 18 + .17f * Abs(a.X - b.X)));
        float roots = Sqrt(height + clearance) + Sqrt(clearance);
        float flight = Max(Max(.23f, roots * Sqrt(2f / Gravity)) / traits.Speed,
            Vector2.Distance(a, b) / 760);
        float windup = .095f / traits.Speed;
        float face = wall != 0 ? wall : Sign(b.X - a.X);
        var mode = traits.Travel == TravelMode.Hop ? TravelMode.Hop : TravelMode.Ground;
        Add(new(Act.Jump, a, b, windup + flight, face * 1.32f, mode, roots * roots, windup));
        if (!latch || traits.Travel == TravelMode.Hop)
            Land(b, Min(4, .045f * (clearance + Max(0, b.Y - a.Y))));
    }

    void Land(Vector2 at, float rebound) =>
        legs.Add(new(Act.Land, at, at, (.16f + .015f * rebound) / traits.Speed, legs[^1].Face, Arc: rebound));

    void Add(Leg leg)
    {
        if (legs.Count > 0 && leg.Face * legs[^1].Face < 0)
            legs.Add(new(Act.Idle, leg.From, leg.From, Max(.34f, Abs(leg.Face - legs[^1].Face) / 8), leg.Face));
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
        if (leg.Falling)
        {
            float u = Ease(p);
            lift = Ease(p / .24f) * Ease((1 - p) / .23f);
            if (leg.Mode == TravelMode.Fly)
            {
                phase = Tau * (time * 4.4f * traits.Speed % 1);
                point = Vector2.Lerp(leg.From, leg.To, u);
                speed = 6 * p * (1 - p) * Vector2.Distance(leg.From, leg.To) / leg.Duration;
            }
            else
            {
                float accelerating = Min(time, Terminal / Gravity);
                float fallen = .5f * Gravity * accelerating * accelerating + Terminal * (time - accelerating);
                speed = Gravity * accelerating;
                point = Vector2.Lerp(leg.From, leg.To, u);
                point.Y = Min(leg.To.Y, leg.From.Y + fallen);
                p = .44f + .35f * p;
            }
        }
        else if (leg.Action == Act.Jump)
        {
            if (time < leg.Windup) p = .16f * time / leg.Windup;
            else
            {
                float flight = leg.Duration - leg.Windup;
                float t = (time - leg.Windup) / flight;
                p = .16f + .63f * t;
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
                float cycles = length / (reduced ? Stride(leg.Action) : 2.36f * leg.DrawingStride);
                if (reduced) cycles = Min(cycles, leg.Duration * 1.6f);
                phase = Tau * (cycles * u % 1);
            }
        }
        float prior = index == 0 ? initialHeading : legs[index - 1].Face;
        float turn = Max(.16f, Abs(leg.Face - prior) / 8);
        float heading = prior + (leg.Face - prior) * Ease(time / turn);
        var pose = new Pose(leg.Action, (float)clock, p, heading, phase, speed,
            Direction: side == 0 ? 1 : side, ReducedMotion: reduced, Lift: lift, Travel: leg.Mode,
            StrideDistance: leg.DrawingStride);
        return new(offset + point * scale, Animate(pose), 0);
    }
}
