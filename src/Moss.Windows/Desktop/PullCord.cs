using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

// Dimensions are logical pixels relative to the ceiling anchor. The spool
// can pay out to any pointer position. A motor takes up long extensions,
// leaving the last few links to the spring and the weight of the bob.
internal sealed class PullCord
{
    public static readonly Vector2 Dock = new(57, 14);
    public static readonly Vector2 Outlet = new(0, 9);
    public const float Radius = 9, RestLength = 86, Socket = 17, PullDistance = 38;
    internal static readonly Vector2 Stow = Outlet + Vector2.UnitY * Socket;
    enum Stop { Free, Keeper, Recess }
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
    float spin, winding;
    Stop stop, origin;
    bool pulled, reduced, pushUp, seated, leftKeeper, latchPending;

    public bool Held { get; private set; }
    public bool Docked => !Moving && stop == Stop.Keeper;
    public bool Tucked => !Moving && stop == Stop.Recess;
    public bool NearOutlet => Held && seated;
    public event Action? Latched;
    public bool Moving { get; private set; }
    public float Tilt { get; private set; }
    public Vector2 Center { get; private set; }
    public Vector2 Neck => Center - Socket * new Vector2(Sin(Tilt), Cos(Tilt));
    public Vector2 Lens => Center + 5 * new Vector2(Sin(Tilt), Cos(Tilt));
    // Clear the projecting ferrule as a sideways throw rolls upright at
    // the ceiling. The horizontal keeper can still sit flush at its socket.
    float Ceiling => Max(Dock.Y, Socket * Cos(Tilt) + 2);
    public ReadOnlySpan<Vector2> Points => rope;
    internal static bool InMagnetRange(Vector2 point) =>
        Vector2.DistanceSquared(point, Dock) < MagnetRadius * MagnetRadius;
    public bool NearMagnet => InMagnetRange(Center);
    float Attraction => Held || stop == Stop.Keeper ? Max(0, 1 - Vector2.Distance(Center, Dock) / MagnetRadius) : 0;
    Vector2 Goal => stop switch { Stop.Keeper => Dock, Stop.Recess => Stow, _ => Hang };
    float RestTilt => stop == Stop.Keeper ? PI / 2 : 0;

    public PullCord() => Settle(Stop.Keeper);

    public void SetTravel(float minX, float maxX, float height)
    {
        left = Min(0, minX + Radius);
        right = Max(Dock.X, maxX - Radius);
        bottom = Max(RestLength, height - Radius);
    }

    public void SlideBase(float dx)
    {
        if (Held || stop != Stop.Free || dx == 0) return;
        // A docked ball rides with the magnet. A free one lags the mount
        // until the chain pulls it along. Keep the swing inside the display.
        float lag = Max(Abs(Center.X), RestLength * .74f);
        Center = new(Math.Clamp(Center.X - dx, Max(left, -lag), Min(right, lag)), Center.Y);
        Moving = true;
    }

    void Settle(Stop park)
    {
        stop = park;
        Held = Moving = false;
        velocity = default;
        remainder = spin = winding = 0;
        Center = Goal;
        Tilt = RestTilt;
        ResetRope();
        Contact();
    }

    void Contact()
    {
        if (!latchPending) return;
        latchPending = false;
        Latched?.Invoke();
    }

    void ResetRope()
    {
        reelTravel = 0;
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
        if (stop == Stop.Recess || NearOutlet)
        {
            span = distance;
            return default;
        }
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
        origin = stop;
        seated = stop == Stop.Recess;
        pushUp = Center.Y > Stow.Y + 14;
        leftKeeper = stop != Stop.Keeper;
        Held = Moving = true;
        stop = Stop.Free;
        latchPending = pulled = false;
        winding = 0;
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
        // Hit-test the hand before the moving ferrule clears the ceiling.
        // The visual correction must not shrink the keeper's capture area.
        next.Y = Math.Clamp(next.Y, Dock.Y, bottom);
        float gap = Vector2.Distance(next, Dock);
        if (gap >= MagnetRadius) leftKeeper = true;
        else if (leftKeeper || pulled)
        {
            float u = 1 - gap / MagnetRadius;
            next = Vector2.Lerp(next, Dock, u * u * (3 - 2 * u));
        }
        // The slot is a push latch, not a second magnet. A sweep across
        // the ceiling or a free swing past the plate must never latch it.
        // Use separate capture and escape distances to ignore hand tremor.
        if (next.Y > Stow.Y + 14) pushUp = true;
        else if (next.Y <= Stow.Y + 3 && Abs(next.X) > 15) pushUp = false;
        if (seated)
        {
            if (next.Y >= Stow.Y + 10 || Abs(next.X) >= 15)
            {
                seated = false;
                pushUp = next.Y > Stow.Y + 14;
            }
        }
        else if (pushUp && Abs(next.X) <= 10 && next.Y <= Stow.Y + 3)
            seated = true;
        if (seated) next = Stow;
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
        if (!snapped || Center.Y < start.Y + PullDistance || NearMagnet || seated) return false;
        pulled = true;
        return true;
    }

    public void Release()
    {
        if (!Held) return;
        Held = false;
        // Capture only at the release point. Switching the light or passing
        // the keeper during a later swing cannot change where the bulb rests.
        stop = seated ? Stop.Recess : NearMagnet ? Stop.Keeper : Stop.Free;
        if (stop != Stop.Free)
        {
            latchPending = stop == Stop.Keeper ? leftKeeper : origin != Stop.Recess;
            velocity *= Min(1, 140 / Max(1, velocity.Length()));
        }
        if (reduced) Settle(stop);
    }

    public void Cancel()
    {
        latchPending = false;
        if (Held && (origin == Stop.Keeper && NearMagnet || origin == Stop.Recess && seated))
            stop = origin;
        Settle(stop);
    }

    public void Advance(float seconds, bool reducedMotion)
    {
        reduced = reducedMotion;
        if (!Moving) return;
        if (reducedMotion)
        {
            if (!Held) Settle(stop);
            else
            {
                spin = 0;
                Tilt = NearMagnet ? PI / 2 : Atan2(Center.X, Center.Y - Outlet.Y);
                Center = Center with { Y = Max(Ceiling, Center.Y) };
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
            spin += (stop != Stop.Free || NearOutlet
                ? 940 * (angle - Tilt) - 49 * spin
                : 265 * (angle - Tilt) - 17 * spin) * Tick;
            Tilt += spin * Tick;
            if (Center.Y < Socket + 2) Center = Center with { Y = Max(Ceiling, Center.Y) };
            AdvanceRope();
        }
        // On displays faster than the solver, spread any remaining grip
        // or base motion across the chain without injecting Verlet energy.
        // A moved rail can already have shortened the available travel.
        Center = new(Math.Clamp(Center.X, left, right), Math.Clamp(Center.Y, Ceiling, bottom));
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
        if (stop != Stop.Free)
        {
            velocity += (1050 * (Goal - Center) - 47 * velocity) * Tick;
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
            // A shortening arm amplifies sideways speed. Bleed off part of
            // that gain at the reel so wide pulls swing below the ceiling.
            var tangent = velocity - radial * axis;
            float drag = taut * (3.45f + .85f * Max(0, -radial) / length);
            velocity += (Vector2.UnitY * Gravity - axis * tension - drag * tangent) * Tick;
            // Ramp in the drive after the first weighted release. A brake
            // on the drum slows only its radial motion, preserving the swing.
            // Allow for this tick's travel in the stopping-distance bound.
            if (stretch > 32)
            {
                winding += Tick;
                const float brake = 58000, ramp = 42000;
                float run = Math.Clamp((winding - .032f) / .046f, 0, 1);
                float limit = Min(8100, Sqrt(440 * 440 + 2 * brake * (stretch - 32)
                    + brake * Tick * brake * Tick) - brake * Tick);
                float speed = Vector2.Dot(velocity, axis);
                velocity += axis * Max(-ramp * run * Tick, -limit - speed);
            }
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
        if (Center.Y < Ceiling)
        {
            Center = new(Center.X, Ceiling);
            velocity.Y = Abs(velocity.Y) * .39f;
            if (stop == Stop.Keeper) velocity.X *= .64f;
        }
        float gap = Vector2.DistanceSquared(Center, Goal);
        float turn = Abs(Tilt - RestTilt);
        if (latchPending && gap < 2.25f && turn < .19f) Contact();
        if (gap < .25f * .25f && velocity.LengthSquared() < 4 && turn < .01f && Abs(spin) < .09f)
            Settle(stop);
    }

    float reelTravel;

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
        // Sample the last solver position, even if a faster display already
        // moved the end pin. A sideways pull leaves the lower beads behind.
        // Changes in reel speed send a smaller kick down from the outlet.
        var normal = new Vector2(end.Y - Outlet.Y, Outlet.X - end.X) / Max(1, distance);
        float sweep = Math.Clamp(Vector2.Dot(normal, end - prior[Links]), -40, 40);
        float feed = Math.Clamp(distance - Vector2.Distance(Outlet, prior[Links]), -40, 40) - reelTravel;
        reelTravel += .065f * feed;
        prior[Links] = end;

        float flex = Math.Clamp((distance - 38) / 90, 0, 1);
        float carry = .9f + .045f * flex;
        float room = Math.Clamp(distance * .13f, 8, 64);
        var previous = rope[0];
        for (int i = 1; i < Links; i++)
        {
            float u = i / (float)Links;
            var old = rope[i];
            var p = old + u * shift;
            float taper = 4 * u * (1 - u);
            var guide = Vector2.Lerp(Outlet, end, u) + bow * taper;
            // Neighbouring links pass the bend along. Fade both impulses
            // out at the pinned ends and as the chain folds into the keeper.
            var bend = previous + rope[i + 1] - 2 * old;
            previous = old;
            float kick = (.1f * sweep * u + .12f * feed * (1 - u)) * taper;
            rope[i] = p + carry * (old - prior[i]) + stiffness * (guide - p) +
                Vector2.UnitY * (Gravity * Tick * Tick) + flex * (.1f * bend - kick * normal);
            // A fast reversal can shorten the chain before a wave dies out.
            // Keep the remaining bend proportional to the exposed length.
            float limit = room * taper;
            var offset = rope[i] - guide;
            if (offset.LengthSquared() > limit * limit)
                rope[i] = guide + Vector2.Normalize(offset) * limit;
            rope[i].Y = Max(rope[i].Y, Min(Outlet.Y, end.Y));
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
