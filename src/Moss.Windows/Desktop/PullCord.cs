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
    const float Tick = 1f / 240, Gravity = 2900;
    internal const int Links = 18;
    readonly Vector2[] rope = new Vector2[Links + 1], prior = new Vector2[Links + 1];
    readonly TugGesture tug = new();
    Vector2 velocity, grabOffset, start, previousHand;
    float left = float.NegativeInfinity, right = float.PositiveInfinity, bottom = float.PositiveInfinity;
    float remainder, spin, settling;
    bool pulled, fromDock, returning, reduced;

    public bool Held { get; private set; }
    public bool Docked { get; private set; }
    public bool Moving { get; private set; }
    public float Tilt { get; private set; }
    public Vector2 Center { get; private set; }
    public Vector2 Neck => Center - Socket * new Vector2(Sin(Tilt), Cos(Tilt));
    public Vector2 Lens => Center + 5 * new Vector2(Sin(Tilt), Cos(Tilt));
    public ReadOnlySpan<Vector2> Points => rope;
    public bool NearMagnet => Vector2.DistanceSquared(Center, Dock) < 22 * 22;

    public PullCord() => Settle(true);

    public void SetTravel(float minX, float maxX, float height)
    {
        left = Min(0, minX + Radius);
        right = Max(Dock.X, maxX - Radius);
        bottom = Max(RestLength, height - Radius);
    }

    public void SlideBase(float dx)
    {
        if (Held || Docked || dx == 0) return;
        // A docked ball rides with the magnet. A free one lags the mount
        // until the chain pulls it along. Keep the swing inside the display.
        float lag = Max(Abs(Center.X), RestLength * .74f);
        Center = new(Math.Clamp(Center.X - dx, Max(left, -lag), Min(right, lag)), Center.Y);
        Moving = true;
        settling = 0;
    }

    void Settle(bool park)
    {
        Docked = returning = park;
        Held = Moving = false;
        velocity = default;
        spin = remainder = settling = 0;
        Center = park ? Dock : Hang;
        Tilt = park ? PI / 2 : 0;
        ResetRope();
    }

    void ResetRope()
    {
        Vector2 end = Neck;
        for (int i = 0; i <= Links; ++i)
        {
            float t = i / (float)Links;
            float sag = Math.Clamp(1 - end.Y / (RestLength - Socket), 0, 1) * 16;
            rope[i] = prior[i] = Vector2.Lerp(Outlet, end, t) + Vector2.UnitY * (4 * t * (1 - t) * sag);
        }
    }

    public void Take(Vector2 hand)
    {
        if (Held) return;
        start = previousHand = Center;
        grabOffset = Center - hand;
        tug.Begin(hand);
        fromDock = Docked || returning;
        Held = Moving = true;
        Docked = returning = pulled = false;
        velocity = default;
        settling = 0;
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
        if (gap < 22 && (!fromDock || pulled))
        {
            float u = 1 - gap / 22;
            next = Vector2.Lerp(next, Dock, u * u * (3 - 2 * u));
        }
        if (dt > 0)
        {
            Vector2 impulse = (next - previousHand) / dt;
            impulse *= Min(1, 820 / Max(1, impulse.Length()));
            velocity = Vector2.Lerp(velocity, impulse, 1 - Exp(-21 * dt));
        }
        Center = previousHand = next;
        if (!snapped || Center.Y < start.Y + PullDistance || NearMagnet) return false;
        pulled = true;
        return true;
    }

    public void Release(bool lit)
    {
        if (!Held) return;
        Held = false;
        returning = NearMagnet || !lit || fromDock && !pulled && Vector2.Distance(Center, Dock) < 30;
        settling = 0;
        if (reduced) Settle(returning);
    }

    public void Park()
    {
        if (Held || Docked) return;
        returning = Moving = true;
        settling = 0;
    }

    public void Cancel() => Settle(Held ? fromDock : returning);

    public void Advance(float seconds, bool reducedMotion)
    {
        reduced = reducedMotion;
        if (!Moving) return;
        if (reducedMotion)
        {
            if (!Held) Settle(returning);
            else
            {
                Tilt = NearMagnet ? PI / 2 : Atan2(Center.X, Center.Y);
                ResetRope();
            }
            return;
        }

        remainder += Math.Clamp(seconds, 0, .1f);
        while (remainder >= Tick && Moving)
        {
            remainder -= Tick;
            if (!Held) AdvanceBob();
            if (!Moving) break;
            float angle = Atan2(Center.X, Center.Y);
            float attraction = Math.Clamp(1 - Vector2.Distance(Center, Dock) / 37, 0, 1);
            angle += (PI / 2 - angle) * attraction;
            // The neck trails the hand, then swings through vertical.
            spin += (265 * (angle - Tilt) - 17 * spin) * Tick;
            Tilt += spin * Tick;
            AdvanceRope();
        }
        // On displays faster than the solver, spread any remaining grip
        // or base motion across the chain without injecting Verlet energy.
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
        settling += Tick;
        Vector2 goal = returning ? Dock : Hang;
        float gap = Vector2.Distance(Center, goal);
        if (returning)
        {
            // A finite reel force keeps a long return from teleporting.
            // Keep some impact speed for the steel-on-steel rebound.
            var force = 245 * (Dock - Center) - 16 * velocity;
            velocity += force * (Tick * Min(1, 6000 / Max(1, force.Length())));
            velocity *= Min(1, ReelLimit(gap, 315) / Max(1, velocity.Length()));
        }
        else
        {
            float length = Max(1, Center.Length());
            Vector2 axis = Center / length;
            float radial = Vector2.Dot(velocity, axis);
            // The chain can pull but cannot push. Dampen the pendulum
            // independently so the bob swings after the reel takes up slack.
            float stretch = length - RestLength;
            float tension = Math.Clamp(Gravity + stretch * 178 + radial * 11.7f, 0, Gravity + 6000);
            var tangent = velocity - radial * axis;
            velocity += (Vector2.UnitY * Gravity - axis * tension - 3.65f * tangent) * Tick;
            float inward = -Vector2.Dot(velocity, axis);
            velocity += Max(0, inward - ReelLimit(stretch - 32, 440)) * axis;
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
        if (gap < .25f && velocity.LengthSquared() < 4 && Abs(spin) < .09f || settling > 6)
            Settle(returning);
    }

    // v² = v₀² + 2as. Brake a full-screen pull before the final spring
    // travel so it rebounds by the same amount as a short one.
    static float ReelLimit(float travel, float landingSpeed) =>
        Min(2550, Sqrt(landingSpeed * landingSpeed + 9000 * Max(0, travel)));

    // Position-based chain with gravity and two pinned ends. Feed out the
    // beads under tension and give the chain slack near the magnetic keeper.
    void AdvanceRope()
    {
        var end = Neck;
        var shift = end - rope[Links];
        float distance = Vector2.Distance(Outlet, end);
        float slack = 11 * Math.Clamp(1 - end.Y / (RestLength - Socket), 0, 1);
        float length = (distance + slack) / Links;
        for (int i = 1; i < Links; i++)
        {
            float u = i / (float)Links;
            var old = rope[i];
            var p = old + u * shift;
            rope[i] = p + .963f * (old - prior[i]) + Vector2.UnitY * (Gravity * Tick * Tick);
            prior[i] = p;
        }
        rope[Links] = end;
        for (int pass = 0; pass < 5; pass++)
        for (int j = 0; j < Links; j++)
        {
            int i = (pass & 1) == 0 ? j : Links - 1 - j;
            Vector2 delta = rope[i + 1] - rope[i];
            float d = Max(.001f, delta.Length());
            var correction = delta * ((d - length) / d);
            if (i != 0) rope[i] += correction * (i == Links - 1 ? 1 : .5f);
            if (i != Links - 1) rope[i + 1] -= correction * (i == 0 ? 1 : .5f);
        }
    }
}
