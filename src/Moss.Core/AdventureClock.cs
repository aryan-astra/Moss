using System.Numerics;

namespace Moss.Core;

/// <summary>Uses wall time for inactivity, independently of animation tempo.</summary>
public sealed class AdventureClock
{
    Vector2? anchor;
    float seconds;
    int turn;
    bool automatic, packed, resting;

    public void Reset()
    {
        anchor = null;
        seconds = 0;
        resting = false;
    }

    public void Begin(Vector2 pointer, Activity activity, bool byItself)
    {
        Reset();
        automatic = byItself;
        anchor = pointer;
        if (activity == Activity.ClearHouse) packed = true;
        if (activity is Activity.Build or Activity.Home) packed = false;
    }

    public bool Interrupted(PointerSample input, float dpi, float dt, bool settled, bool typing)
    {
        seconds += dt;
        if (automatic) return typing || Engaged(input) || Moved(input.Position, 5 * dpi);
        // Let the studio minimize and ignore the mouse release that started us.
        if (seconds < .25f) return false;
        if (input.Pressed != Buttons.None || input.Wheel != 0) return true;
        if (!settled) return false;
        if (!resting) anchor = input.Position;
        resting = true;
        return Moved(input.Position, 52 * dpi);
    }

    public Activity? Next(PointerSample input, float dt, float dpi, bool busy, Preferences prefs, bool hasHome)
    {
        if (!prefs.Explore || prefs.ReducedMotion || busy || Engaged(input) || Moved(input.Position, 3 * dpi))
        {
            Reset();
            anchor = input.Position;
            return null;
        }
        anchor ??= input.Position;
        seconds += dt;
        if (seconds < 42) return null;
        Reset();
        var toy = prefs.Pet switch
        {
            Species.Cat or Species.BlackCat or Species.Mouse => Activity.Yarn,
            Species.Dog or Species.Bear or Species.Penguin => Activity.Football,
            Species.Octopus or Species.Duck or Species.Aviator or Species.Panda => Activity.Bubble,
            _ => Activity.Butterfly
        };
        return (turn++ % 4) switch
        {
            0 => toy,
            1 when !packed => hasHome ? Activity.Home : Activity.Build,
            2 => Activity.Perch,
            _ => Activity.Roam
        };
    }

    bool Moved(Vector2 point, float radius) =>
        anchor is Vector2 start && Vector2.DistanceSquared(start, point) > radius * radius;

    static bool Engaged(PointerSample sample) =>
        sample.Busy || sample.Volume || sample.Held != Buttons.None || sample.Pressed != Buttons.None || sample.Wheel != 0;
}
