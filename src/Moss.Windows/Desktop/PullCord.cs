using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

// Dimensions are logical pixels relative to the ceiling anchor. The spool
// can pay out to any pointer position. After release gravity swings the
// bob and a damped spring retracts the extra length.
internal sealed class PullCord
{
    public static readonly Vector2 Dock = new(57, 14);
    public static readonly Vector2 Outlet = new(0, 9);
    public const float Radius = 9, RestLength = 86, Socket = 17, PullDistance = 38;
    static readonly Vector2 Hang = new(0, RestLength);
    const double Step = 1d / 240;
    const float Tick = (float)Step, Gravity = 2900, Spring = 178, MagnetRadius = 22;
    internal static readonly float UnloadedLength = RestLength - Outlet.Y - Gravity / Spring;
    internal const int Links = 18;
    readonly Vector2[] rope = new Vector2[Links + 1], prior = new Vector2[Links + 1];
    readonly TugGesture tug = new();
    Vector2 velocity, grabOffset, start;
    float left = float.NegativeInfinity, right = float.PositiveInfinity, bottom = float.PositiveInfinity;
    double remainder;
    float spin;
    bool pulled, fromDock, returning, reduced;

    public bool Held { get; private set; }
    public bool Docked { get; private set; }
    public bool Moving { get; private set; }
    public float Tilt { get; private set; }
    public Vector2 Center { get; private set; }
    public Vector2 Neck => Center - Socket * new Vector2(Sin(Tilt), Cos(Tilt));
    public Vector2 Lens => Center + 5 * new Vector2(Sin(Tilt), Cos(Tilt));
    public ReadOnlySpan<Vector2> Points => rope;
    internal static bool InMagnetRange(Vector2 point) =>
        Vector2.DistanceSquared(point, Dock) < MagnetRadius * MagnetRadius;
    public bool NearMagnet => InMagnetRange(Center);
    float Attraction => Held || returning ? Max(0, 1 - Vector2.Distance(Center, Dock) / MagnetRadius) : 0;

    public PullCord() => Settle(true);

    public void SetTravel(float minX, float maxX, float height)
    {
        left = Min(0, minX + Radius);
        right = Max(Dock.X, maxX - Radius);
        bottom = Max(RestLength, height - Radius);
    }

    public void SlideBase(float dx)
    {
        if (Held || returning || dx == 0) return;
        // A docked ball rides with the magnet. A free one lags the mount
        // until the chain pulls it along. Keep the swing inside the display.
        float lag = Max(Abs(Center.X), RestLength * .74f);
        Center = new(Math.Clamp(Center.X - dx, Max(left, -lag), Min(right, lag)), Center.Y);
        Moving = true;
    }

    void Settle(bool park)
    {
        Docked = returning = park;
        Held = Moving = false;
        velocity = default;
        remainder = spin = 0;
        Center = park ? Dock : Hang;
        Tilt = park ? PI / 2 : 0;
        ResetRope();
    }

    void ResetRope()
    {
        Vector2 end = Neck;
        var bow = Bow(end, Vector2.Distance(Outlet, end), out _);
        for (int i = 0; i <= Links; ++i)
        {
            float t = i / (float)Links;
            rope[i] = prior[i] = Vector2.Lerp(Outlet, end, t) + bow * (4 * t * (1 - t));
        }
    }

    // The unloaded spring leaves a short loop, plus a few pixels of play
    // at the keeper. Bias a vertical fold sideways so the links don't stack.
    Vector2 Bow(Vector2 end, float distance, out float span)
    {
        span = Max(distance, UnloadedLength - Socket + 5 * Attraction);
        if (span == distance) return default;
        float sag = Sqrt(3f / 16 * (span * span - distance * distance));
        float side = Max(0, 1 - Abs(end.X) / 30);
        return Vector2.Normalize(new(side, 1)) * sag;
    }

    public void Take(Vector2 hand)
    {
        if (Held) return;
        start = Center;
        grabOffset = Center - hand;
        tug.Begin(hand);
        fromDock = returning;
        Held = Moving = true;
        Docked = returning = pulled = false;
        velocity = default;
    }

    // Judge the user's hand before magnet attraction or reel physics can
    // add velocity. Only a fresh grab can arm another switch.
    public bool Drag(Vector2 hand, float dt, bool release = false)
    {
        if (!Held) return false;
        bool snapped = !pulled && tug.Step(hand, dt, release);
        Vector2 next = hand + grabOffset;
        next.X = Math.Clamp(next.X, left, right);
        next.Y = Math.Clamp(next.Y, Dock.Y, bottom);
        float gap = Vector2.Distance(next, Dock);
        if (gap < MagnetRadius && (!fromDock || pulled))
        {
            float u = 1 - gap / MagnetRadius;
            next = Vector2.Lerp(next, Dock, u * u * (3 - 2 * u));
        }
        if (dt > .12f || !float.IsFinite(dt)) velocity = default;
        else if (dt > 0)
        {
            // Bound the throw after filtering the pointer samples.
            // A flick between two frames must still carry momentum at 240 Hz.
            float decay = Exp(-21 * dt);
            velocity = decay * velocity + (next - Center) * ((1 - decay) / dt);
            velocity *= Min(1, 820 / Max(1, velocity.Length()));
        }
        Center = next;
        if (!snapped || Center.Y < start.Y + PullDistance || NearMagnet) return false;
        pulled = true;
        return true;
    }

    public void Release()
    {
        if (!Held) return;
        Held = false;
        // Capture only at the release point. Switching the light or passing
        // the keeper during a later swing cannot change where the bulb rests.
        if (NearMagnet)
        {
            returning = Moving = true;
            velocity *= Min(1, 140 / Max(1, velocity.Length()));
        }
        if (reduced) Settle(returning);
    }

    public void Cancel() => Settle(Held ? fromDock && NearMagnet : returning);

    public void Advance(float seconds, bool reducedMotion)
    {
        reduced = reducedMotion;
        if (!Moving) return;
        if (reducedMotion)
        {
            if (!Held) Settle(returning);
            else
            {
                Tilt = NearMagnet ? PI / 2 : Atan2(Center.X, Center.Y - Outlet.Y);
                ResetRope();
            }
            return;
        }

        remainder += Math.Clamp(seconds, 0, .1f);
        while (remainder >= Step && Moving)
        {
            remainder -= Step;
            if (!Held) AdvanceBob();
            if (!Moving) break;
            float angle = Atan2(Center.X, Center.Y - Outlet.Y);
            angle += (PI / 2 - angle) * Attraction;
            // The neck trails the hand, then swings through vertical.
            spin += (265 * (angle - Tilt) - 17 * spin) * Tick;
            Tilt += spin * Tick;
            AdvanceRope();
        }
        // On displays faster than the solver, spread any remaining grip
        // or base motion across the chain without injecting Verlet energy.
        // A moved rail can already have shortened the available travel.
        Center = new(Math.Clamp(Center.X, left, right), Math.Clamp(Center.Y, Dock.Y, bottom));
        var shift = Neck - rope[Links];
        if (shift != default)
        {
            for (int i = 1; i < Links; ++i)
            {
                var delta = shift * (i / (float)Links);
                rope[i] += delta;
                prior[i] += delta;
            }
            rope[Links] = Neck;
        }
    }

    void AdvanceBob()
    {
        if (returning)
        {
            velocity += (245 * (Dock - Center) - 16 * velocity) * Tick;
        }
        else
        {
            Vector2 arm = Center - Outlet;
            float length = arm.Length();
            Vector2 axis = arm / length;
            float radial = Vector2.Dot(velocity, axis);
            float stretch = length - (RestLength - Outlet.Y);
            // The weight preloads the spring at rest. With slack the chain
            // exerts no tension, even when the bulb is falling quickly.
            float spring = Gravity + Spring * stretch;
            float taut = Math.Clamp(spring / Gravity, 0, 1);
            float tension = Math.Clamp(spring + radial * 11.7f * taut, 0, Gravity + 6000);
            // Ease off tension early enough for gravity to brake a long
            // return (v² = v₀² + 2as). Never overwrite an inward throw.
            float limit = Min(2550, Sqrt(440 * 440 + 4700 * Max(0, stretch - 32)));
            tension = Min(tension, Max(0, 85 * (radial + limit)));

            // A shortening arm amplifies sideways speed. Bleed off part of
            // that gain at the reel so wide pulls swing below the ceiling.
            var tangent = velocity - radial * axis;
            float drag = taut * (3.45f + .85f * Max(0, -radial) / length);
            velocity += (Vector2.UnitY * Gravity - axis * tension - drag * tangent) * Tick;
        }
        Center += velocity * Tick;
        if (Center.X < left || Center.X > right)
        {
            Center = new(Math.Clamp(Center.X, left, right), Center.Y);
            velocity.X *= -.28f;
        }
        if (Center.Y > bottom)
        {
            Center = new(Center.X, bottom);
            velocity.Y = -Abs(velocity.Y) * .24f;
        }
        if (Center.Y < Dock.Y)
        {
            Center = new(Center.X, Dock.Y);
            velocity.Y = Abs(velocity.Y) * .39f;
            if (returning) velocity.X *= .64f;
        }
        var goal = returning ? Dock : Hang;
        if (Vector2.DistanceSquared(Center, goal) < .25f * .25f && velocity.LengthSquared() < 4 &&
            Abs(Tilt - (returning ? PI / 2 : 0)) < .01f && Abs(spin) < .09f)
            Settle(returning);
    }

    // Position-based chain with gravity and two pinned ends. Feed out the
    // beads under tension and give the chain slack near the magnetic keeper.
    void AdvanceRope()
    {
        var end = Neck;
        var shift = end - rope[Links];
        float distance = Vector2.Distance(Outlet, end);
        var bow = Bow(end, distance, out float span);
        float length = span / Links;
        float stiffness = .002f + .025f / (1 + distance / RestLength);
        for (int i = 1; i < Links; i++)
        {
            float u = i / (float)Links;
            var old = rope[i];
            var p = old + u * shift;
            var guide = Vector2.Lerp(Outlet, end, u) + bow * (4 * u * (1 - u));
            rope[i] = p + .9f * (old - prior[i]) + stiffness * (guide - p) + Vector2.UnitY * (Gravity * Tick * Tick);
            prior[i] = p;
        }
        rope[Links] = end;
        for (int pass = 0; pass < 5; pass++)
        for (int j = 0; j < Links; j++)
        {
            int i = (pass & 1) == 0 ? j : Links - 1 - j;
            Vector2 delta = rope[i + 1] - rope[i];
            float d = delta.Length();
            if (d <= length) continue; // A slack link must not push its neighbour.
            var correction = delta * ((d - length) / d);
            if (i != 0) rope[i] += correction * (i == Links - 1 ? 1 : .5f);
            if (i != Links - 1) rope[i + 1] -= correction * (i == 0 ? 1 : .5f);
        }
    }
}
