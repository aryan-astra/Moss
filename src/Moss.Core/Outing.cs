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
    Species pet;
    IReadOnlyList<Rectangle>? surfaces;
    float scale, facing, elapsed;
    bool reduced;
    int stop, nextCue;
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
        Vector2? ledge = null, Species pet = Species.Cat, IReadOnlyList<Rectangle>? surfaces = null)
    {
        Stop(kind is Activity.ClearHouse or Activity.Build || area != work || scale != petScale || this.pet != pet);
        if (kind is Activity.Follow or Activity.ClearHouse) return;
        if (kind is not (Activity.Roam or Activity.Perch or Activity.Build or Activity.Home or
            Activity.TopLeft or Activity.TopRight or Activity.BottomLeft or Activity.BottomRight))
            throw new ArgumentOutOfRangeException(nameof(kind));
        work = area;
        scale = petScale;
        this.pet = pet;
        this.surfaces = surfaces;
        reduced = reducedMotion;
        Ground = from;
        Current = kind;
        stop = nextCue = 0;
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
        trip.Start(Ground, goal, scale, reduced, work, pet, surfaces);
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

    readonly record struct Builder(Act Gather, Act Place, SoundCue Material, float Reach);

    // Forage, carry, then shape the material. Only the residents with timber
    // or bamboo to fit use the two-stroke building action.
    Builder Style => pet switch
    {
        Species.Cat => new(Act.Sniff, Act.Both, SoundCue.Drop, 54),
        Species.BlackCat => new(Act.Pounce, Act.Both, SoundCue.Sparkle, 69),
        Species.Bean => new(Act.Pounce, Act.Wave, SoundCue.Sparkle, 100),
        Species.Dog => new(Act.Sniff, Act.Build, SoundCue.Wood, 123),
        Species.Bird => new(Act.Sniff, Act.Build, SoundCue.Flutter, 119),
        Species.Finch => new(Act.Sniff, Act.Wave, SoundCue.Flutter, 106),
        Species.Aviator => new(Act.Shake, Act.Build, SoundCue.Wood, 125),
        Species.Octopus => new(Act.Drag, Act.Both, SoundCue.Pop, 55),
        Species.Rabbit => new(Act.Sniff, Act.Both, SoundCue.Drag, 94),
        Species.Penguin => new(Act.Shake, Act.Kick, SoundCue.Drop, 59),
        Species.Duck => new(Act.Sniff, Act.Wave, SoundCue.Pop, 78),
        Species.Bear => new(Act.Sniff, Act.Kick, SoundCue.Drop, 74),
        Species.Fox => new(Act.Pounce, Act.Both, SoundCue.Drag, 125),
        Species.Panda => new(Act.Stretch, Act.Build, SoundCue.Wood, 64),
        Species.Mouse => new(Act.Sniff, Act.Build, SoundCue.Wood, 89),
        Species.Hedgehog => new(Act.Sniff, Act.Both, SoundCue.Flutter, 52),
        _ => throw new ArgumentOutOfRangeException(nameof(pet))
    };

    FollowerFrame Construct()
    {
        const int rounds = 3;
        var style = Style;
        var traits = Personality.For(pet);
        float cycle = 3.1f / MathF.Sqrt(traits.Speed);
        float total = rounds * cycle;
        float cycles = elapsed / cycle;
        int round = (int)cycles;
        float p = cycles - round;
        Progress = Math.Min(1, (round + .25f * p + .75f * Ease((p - .58f) / .42f)) / rounds);

        // Fire each contact once, even if the frame crossed a cycle boundary.
        bool joints = style.Place == Act.Build;
        int cues = joints ? 4 : 3;
        while (nextCue < rounds * cues)
        {
            int beat = nextCue % cues;
            float contact = beat switch
            {
                0 => .34f, 1 => .61f,
                2 => .62f + .38f * (joints ? .35f : .42f),
                _ => .62f + .38f * .8f
            };
            if (cycles < nextCue / cues + contact) break;
            nextCue++;
            Sound?.Invoke(beat switch { 0 => SoundCue.Grab, 1 => SoundCue.Drop, _ => style.Material });
        }

        float turn = reduced ? 0 : facing * 1.18f;
        if (elapsed < total)
        {
            if (reduced) return Perform(Act.Sit, Math.Min(.6f, elapsed));
            turn *= Ease(elapsed / .22f) * (1 - 2 * Ease(p / .1f) * Ease((.5f - p) / .13f));
            float available = facing < 0 ? work.Right - goal.X : goal.X - work.Left;
            float reach = Math.Clamp(available / scale - 74, 0, style.Reach * (1 - .1f * round));
            if (p < .62f)
            {
                bool returning = p >= .4f;
                float t = Math.Clamp((p - (returning ? .4f : 0)) / .22f, 0, 1);
                float u = returning ? 1 - Ease(t) : Ease(t);
                Ground -= Vector2.UnitX * (facing * reach * u * scale);
                if (p >= .22f && !returning)
                    return Perform(style.Gather, Duration(style.Gather) * (p - .22f) / .18f, turn, -facing);

                float speed = reach * 6 * t * (1 - t) / (.22f * cycle);
                var gait = reach > 88 ? Act.Run : Act.Walk;
                float phase = MathF.Tau * (reach * Ease(t) / Stride(gait) % 1);
                float lift = 0;
                var mode = TravelMode.Ground;
                if (traits.Travel is TravelMode.Fly or TravelMode.Hop)
                {
                    mode = traits.Travel;
                    lift = 4 * t * (1 - t);
                    Ground -= Vector2.UnitY * (lift * scale * Math.Min(32, traits.Leap * .55f));
                    if (mode == TravelMode.Fly) phase = MathF.Tau * (3 * t % 1);
                    else gait = Act.Jump;
                }
                return new(Ground, Animate(new(gait, elapsed, t, turn, phase, speed,
                    Direction: returning ? facing : -facing, Lift: lift, Travel: mode)), 0);
            }
            return Perform(style.Place, Duration(style.Place) * (p - .62f) / .38f, turn, facing);
        }

        if (nextCue == rounds * cues)
        {
            nextCue++;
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
