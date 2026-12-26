using System.Numerics;

namespace Moss.Core;

/// <summary>Uses wall time for inactivity, independently of animation tempo.</summary>
public sealed class AdventureClock(int? seed = null)
{
    readonly Random random = seed is int value ? new(value) : Random.Shared;
    Vector2? anchor, quietPoint;
    Vector2? hand;
    float approachGrace;
    float seconds, delay, launchAge;
    Activity previous;
    bool automatic, packed, resting;

    public void Reset()
    {
        anchor = quietPoint = null;
        hand = null;
        approachGrace = 0;
        seconds = delay = launchAge = 0;
        resting = false;
    }

    public void Begin(Vector2 pointer, Activity activity, bool byItself)
    {
        Reset();
        automatic = byItself;
        previous = activity;
        anchor = quietPoint = pointer;
        if (activity == Activity.ClearHouse) packed = true;
        if (activity is Activity.Build or Activity.Home) packed = false;
    }

    public bool Interrupted(PointerSample input, float dpi, float dt, bool settled, bool typing,
        Vector2? restingPet = null)
    {
        // A cottage may be a full screen away. A deliberate approach should
        // reach the sleeping pet before ordinary movement sends it homeward.
        var from = hand ?? anchor;
        hand = input.Position;
        if (settled && restingPet is Vector2 goal && from is Vector2 previous && !typing && !Engaged(input))
        {
            var travel = input.Position - previous;
            var toward = goal - previous;
            if (travel != Vector2.Zero)
            {
                float alignment = Vector2.Dot(travel, toward);
                approachGrace = alignment > .78f * travel.Length() * toward.Length() &&
                    Vector2.DistanceSquared(input.Position, goal) < toward.LengthSquared() ? .28f : 0;
            }
            else approachGrace -= Math.Max(0, dt);
            if (approachGrace > 0) return false;
        }
        if (automatic) return typing || Engaged(input) || Moved(anchor, input.Position, 5 * dpi);
        // Let the studio minimize and ignore the mouse release that started us.
        if (dt > 0 && float.IsFinite(dt)) launchAge += dt;
        if (launchAge < .25f) return false;
        if (input.Pressed != Buttons.None || input.Wheel != 0) return true;
        if (!settled) return false;
        if (!resting) anchor = input.Position;
        resting = true;
        return Moved(anchor, input.Position, 52 * dpi);
    }

    public Activity? Next(PointerSample input, float dt, float dpi, bool busy, Preferences prefs, bool hasHome)
    {
        // A resting visitor can be waiting for its next activity while also
        // watching for an interruption. Reset only the quiet-time counter.
        if (!prefs.Explore || prefs.ReducedMotion || busy || Engaged(input) ||
            Moved(quietPoint, input.Position, 3 * dpi))
        {
            seconds = delay = 0;
            quietPoint = input.Position;
            return null;
        }
        quietPoint ??= input.Position;
        // Draw once per quiet spell. Frame rate and animation tempo should
        // have no bearing on the odds of starting an adventure.
        if (delay == 0) delay = random.Next(32, 59);
        if (dt > 0 && float.IsFinite(dt)) seconds += dt;
        if (seconds < delay) return null;
        seconds = delay = 0;
        quietPoint = input.Position;

        Activity favorite = Personality.For(prefs.Pet).Favorite;
        Activity choice = Draw();
        if (choice == previous) choice = Draw();
        previous = choice;
        return choice;

        Activity Draw() => random.Next(100) switch
        {
            < 26 => favorite,
            < 34 => Activity.Football,
            < 42 => Activity.Yarn,
            < 65 => Activity.Perch,
            < 82 when !packed => hasHome ? Activity.Home : Activity.Build,
            _ => Activity.Roam
        };
    }

    static bool Moved(Vector2? origin, Vector2 point, float radius) =>
        origin is Vector2 start && Vector2.DistanceSquared(start, point) > radius * radius;

    static bool Engaged(PointerSample sample) =>
        sample.Busy || sample.Volume || sample.Toy || sample.Held != Buttons.None ||
        sample.Pressed != Buttons.None || sample.Wheel != 0;
}
