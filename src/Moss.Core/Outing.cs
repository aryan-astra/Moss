using System.Drawing;
using System.Numerics;
using static Moss.Core.Choreography;

namespace Moss.Core;

/// <summary>Visits, construction and rest share one physical ground point with the follower.</summary>
public sealed class Outing
{
    static readonly Activity[] Tour = [Activity.BottomLeft, Activity.TopLeft, Activity.TopRight, Activity.BottomRight];
    static readonly Act[] Greetings = [Act.Sniff, Act.Wave, Act.Shake, Act.Groom];
    readonly Excursion trip = new();
    Rectangle work;
    float scale, facing, elapsed;
    bool reduced;
    int stop, knocks;
    Vector2 goal;
    public Activity Current { get; private set; }
    public bool Active => Current != Activity.Follow;
    public bool Resting => Active && trip.Arrived && Current is not (Activity.Build or Activity.Roam);
    public Vector2 Ground { get; private set; }
    public Vector2 Door { get; private set; }
    public float Progress { get; private set; }
    public event Action<SoundCue>? Sound;

    public void Stop(bool pack = false)
    {
        Current = Activity.Follow;
        if (pack || Progress < 1) Progress = 0;
    }

    public void Start(Activity kind, Vector2 from, Rectangle area, float petScale, bool reducedMotion,
        Vector2? ledge = null)
    {
        Stop(kind is Activity.ClearHouse or Activity.Build || area != work || scale != petScale);
        if (kind is Activity.Follow or Activity.ClearHouse) return;
        if (kind is not (Activity.Roam or Activity.Perch or Activity.Build or Activity.Home or
            Activity.TopLeft or Activity.TopRight or Activity.BottomLeft or Activity.BottomRight))
            throw new ArgumentOutOfRangeException(nameof(kind));
        work = area;
        scale = petScale;
        reduced = reducedMotion;
        Ground = from;
        Current = kind;
        stop = knocks = 0;
        if (kind == Activity.Home && Progress < 1) Current = Activity.Build;

        if (Current == Activity.Build)
        {
            // Leave room for a builder beside the door, even on a narrow display.
            float unit = Math.Min(scale, Math.Min(area.Width / 288f, area.Height / 264f));
            facing = from.X < area.Left + area.Width * .5f ? -1 : 1;
            float inset = Math.Min(area.Width * .5f, 155 * unit);
            Door = new(facing < 0 ? area.Left + inset : area.Right - inset, area.Bottom - 24 * unit);
            Travel(Door - new Vector2(facing * 137 * unit, 0));
        }
        else if (Current == Activity.Home) GoInside();
        else if (Current == Activity.Perch)
        {
            var top = Excursion.Corner(work, scale, Activity.TopLeft);
            Travel(ledge ?? new Vector2(area.Left + area.Width * .5f, top.Y));
        }
        else Travel(Excursion.Corner(work, scale, Current == Activity.Roam ? Tour[0] : Current));
    }

    void Travel(Vector2 destination)
    {
        goal = destination;
        elapsed = 0;
        trip.Start(Ground, goal, scale, reduced, work);
    }

    void GoInside()
    {
        Current = Activity.Home;
        Travel(Door - new Vector2(0, 6 * scale));
    }

    public FollowerFrame Step(float dt)
    {
        if (!Active) throw new InvalidOperationException("No outing is in progress.");
        dt = Math.Clamp(float.IsFinite(dt) ? dt : 0, 0, .25f);
        if (!trip.Arrived)
        {
            var frame = trip.Step(dt);
            Ground = frame.Origin;
            return frame;
        }
        Ground = goal;
        elapsed += dt;
        if (Current == Activity.Build) return Construct();

        if (Current == Activity.Roam)
        {
            Act action = reduced ? Act.Sit : Greetings[stop];
            var frame = Perform(action, elapsed);
            if (elapsed >= Duration(action))
            {
                if (++stop == Tour.Length) Stop();
                else Travel(Excursion.Corner(work, scale, Tour[stop]));
            }
            return frame;
        }

        // Let the pet settle once. Repeating Lie or Sit from progress zero
        // would make it stand up again every few seconds.
        float age = elapsed;
        if (Current != Activity.Home && !reduced)
        {
            Act greet = Current == Activity.Perch ? Act.Sniff : Act.Wave;
            if (age < Duration(greet)) return Perform(greet, age);
            age -= Duration(greet);
        }
        foreach (Act action in (ReadOnlySpan<Act>)[Act.Sit, Act.Lie])
        {
            if (age < Duration(action)) return Perform(action, age);
            age -= Duration(action);
        }
        return Perform(Act.Sleep, age);
    }

    FollowerFrame Construct()
    {
        const int rounds = 4;
        float cycle = Duration(Act.Build);
        float total = rounds * cycle;
        float turn = facing * 1.18f * Ease(elapsed / .32f);
        if (elapsed < total)
        {
            Progress = elapsed / total;
            // Match the downstrokes of both paw swings, independent of frame rate.
            while (knocks < rounds * 2 && elapsed >= cycle * (knocks / 2 + (knocks % 2 == 0 ? .35f : .8f)))
            {
                knocks++;
                Sound?.Invoke(SoundCue.Wood);
            }
            return Perform(Act.Build, elapsed, turn, facing);
        }

        if (Progress < 1)
        {
            Progress = 1;
            Sound?.Invoke(SoundCue.Complete);
        }
        float celebration = elapsed - total;
        var frame = Perform(reduced ? Act.Sit : Act.Wave, celebration, turn * (1 - Ease(celebration / .32f)));
        if (celebration >= Duration(Act.Wave)) GoInside();
        return frame;
    }

    FollowerFrame Perform(Act action, float time, float heading = 0, float direction = 1)
    {
        var pose = Preview(action, time, heading) with { ReducedMotion = reduced, Direction = direction };
        if (action == Act.Sleep) pose = pose with { Progress = Math.Min(time / Duration(action), 1), Gaze = 0 };
        if (reduced) pose = pose with { Twitch = 0, Gaze = 0 };
        return new(Ground, pose, 0);
    }
}
