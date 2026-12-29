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
    IReadOnlyList<WindowSurface> surfaces = [];
    Personality traits;
    float scale, unit, facing, elapsed;
    bool reduced, onWindow, recovering;
    int stop, nextCue;
    Vector2 goal;
    Vector2 departure;
    Pose homePose;
    public Activity Current { get; private set; }
    public bool Active => Current != Activity.Follow;
    public bool Resting => Active && !recovering && trip.Arrived && Current is not (Activity.Build or Activity.Roam) &&
        (Current != Activity.Home || Inside == 1 && !Leaving);
    public float Inside { get; private set; }
    public bool Leaving { get; private set; }
    public Vector2 Ground { get; private set; }
    public Vector2 Door { get; private set; }
    public float Progress { get; private set; }
    public event Action<SoundCue>? Sound;

    // Height of the seated paws above the step. Leave enough overlap with
    // the foreground lip for the pet and home to round to different pixels.
    public static float BedHeight(Species pet) => pet switch
    {
        Species.Dog => 8,
        Species.Cat or Species.Rabbit or Species.Fox => 11,
        Species.Bean or Species.Bear => 14,
        Species.Hedgehog or Species.Panda => 15,
        Species.BlackCat or Species.Bird => 16,
        Species.Mouse or Species.Finch or Species.Aviator => 17,
        Species.Duck or Species.Penguin or Species.Octopus => 18,
        _ => throw new ArgumentOutOfRangeException(nameof(pet))
    };

    public void Stop(bool pack = false)
    {
        Current = Activity.Follow;
        onWindow = recovering = false;
        surfaces = [];
        Inside = 0;
        Leaving = false;
        if (pack || Progress < 1) Progress = 0;
    }

    public void Start(Activity kind, Vector2 from, Rectangle area, float petScale, bool reducedMotion,
        Vector2? ledge = null, Species pet = Species.Cat, IReadOnlyList<Rectangle>? surfaces = null) =>
        Start(kind, from, area, petScale, new Preferences { Pet = pet, ReducedMotion = reducedMotion },
            ledge, WindowSurface.Wrap(surfaces));

    internal void Start(Activity kind, Vector2 from, Rectangle area, float petScale, Preferences options,
        Vector2? ledge, IReadOnlyList<WindowSurface> surfaces)
    {
        Species pet = options.Pet;
        Stop(kind is Activity.ClearHouse or Activity.Build || area != work || scale != petScale || this.pet != pet);
        if (kind is Activity.Follow or Activity.ClearHouse) return;
        if (kind is not (Activity.Roam or Activity.Perch or Activity.Build or Activity.Home or
            Activity.TopLeft or Activity.TopRight or Activity.BottomLeft or Activity.BottomRight))
            throw new ArgumentOutOfRangeException(nameof(kind));
        work = area;
        scale = petScale;
        unit = Math.Min(Math.Min(scale, 6), Math.Min(area.Width / 288f, area.Height / 264f));
        this.pet = pet;
        this.surfaces = surfaces;
        traits = Personality.For(options);
        reduced = options.ReducedMotion;
        Ground = from;
        Current = kind;
        stop = nextCue = 0;
        if (kind == Activity.Home && Progress < 1) Current = Activity.Build;

        if (Current == Activity.Build)
        {
            // Leave room for a builder beside the door, even on a narrow display.
            facing = from.X < area.Left + area.Width * .5f ? -1 : 1;
            float inset = Math.Min(area.Width * .5f, 155 * unit);
            Door = new(facing < 0 ? area.Left + inset : area.Right - inset,
                Math.Max(area.Top + 244 * unit, area.Bottom - 24 * unit));
            Travel(Door - new Vector2(facing * 137 * unit, 0));
        }
        else if (Current == Activity.Home) GoInside();
        else if (Current == Activity.Perch)
        {
            onWindow = ledge.HasValue;
            var top = Excursion.Corner(work, scale, Activity.TopLeft);
            Travel(ledge ?? new Vector2(area.Left + area.Width * .5f, top.Y));
        }
        else Travel(Excursion.Corner(work, scale, Current == Activity.Roam ? Tour[0] : Current));
    }

    void Travel(Vector2 destination)
    {
        goal = destination;
        elapsed = 0;
        trip.Start(Ground, goal, scale, reduced, work, traits, surfaces);
    }

    internal bool WatchingWindows => Active && (onWindow || trip.WatchingWindows);

    // Only recheck occupied and upcoming contacts. Movement of an unrelated
    // window should never restart a climb or wake a sleeping companion.
    internal bool RefreshWindows(IReadOnlyList<WindowSurface> current)
    {
        if (!WatchingWindows) return false;
        surfaces = current;
        if ((!onWindow || current.Any(s => s.Supports(goal, scale))) && trip.Supported(current)) return false;
        goal = WindowSurface.Below(Ground, work, scale, current);
        onWindow = current.Any(s => s.Supports(goal, scale));
        recovering = true;
        trip.Start(Ground, goal, scale, reduced, work, traits, current, slipping: true);
        return true;
    }

    void GoInside()
    {
        Current = Activity.Home;
        // Approach from the nearer side of the step, outside the front lip.
        // The last few steps belong to the doorway, not the travel planner.
        if (Ground.X != Door.X) facing = MathF.Sign(Door.X - Ground.X);
        homePose = default;
        Travel(Door + new Vector2(-44 * facing, 4) * unit);
    }

    /// <summary>Keep stepping until Active clears, then resume at the outside contact.</summary>
    public bool LeaveHome()
    {
        if (Leaving) return true;
        if (Current != Activity.Home || !trip.Arrived || elapsed <= 0) return false;
        Leaving = true;
        departure = Ground;
        elapsed = 0;
        return true;
    }

    public FollowerFrame Step(float dt)
    {
        if (!Active) throw new InvalidOperationException("No outing is in progress.");
        dt = Math.Clamp(float.IsFinite(dt) ? dt : 0, 0, .25f);
        if (!trip.Arrived || recovering)
        {
            var frame = trip.Step(dt);
            Ground = frame.Origin;
            if (recovering && trip.Arrived) Stop();
            return frame;
        }
        elapsed += dt;
        if (Current == Activity.Home)
        {
            if (Leaving) return Emerge();
            var frame = Nest();
            homePose = frame.Pose;
            return frame;
        }
        Ground = goal;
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

        float age = elapsed;
        if (!reduced)
        {
            Act greet = Current == Activity.Perch ? Act.Sniff : Act.Wave;
            if (age < Duration(greet)) return Perform(greet, age);
            age -= Duration(greet);
        }
        // At a corner the pet has already sat down to wave.
        return Settle(age, 7.6f, seated: !reduced && Current != Activity.Perch);
    }

    FollowerFrame Nest()
    {
        float pace = MathF.Sqrt(traits.Speed);
        float duration = reduced ? .4f : .82f / pace;
        Vector2 bed = Door - Vector2.UnitY * (BedHeight(pet) * unit);
        if (elapsed < duration) return CrossStep(goal, bed, duration, elapsed, 0);
        Ground = bed;
        SetDepth(1);

        // Fold the wings or land the hop before peeking back at the viewer.
        float age = (elapsed - duration) * pace;
        float glance = reduced ? 0 : -facing * .16f;
        if (!reduced)
        {
            if (traits.Travel is TravelMode.Hop or TravelMode.Fly)
            {
                if (age < .2f)
                    return Perform(Act.Land, age / .2f * Duration(Act.Land));
                age -= .2f;
            }
            if (age < .56f)
            {
                float p = age / .56f;
                float look = MathF.Sin(MathF.PI * p);
                var peek = new Pose(Act.Idle, elapsed, p, glance * (Ease(p) + 2 * look),
                    Gaze: -facing * .54f * look, Direction: -facing);
                return new(Ground, Animate(peek), 0);
            }
            age -= .56f;
        }
        return Settle(age, 1.55f, glance);
    }

    FollowerFrame Settle(float age, float sleepAfter, float heading = 0, bool seated = false)
    {
        // Keep the breathing clock running and clamp both clips so a long
        // visit never restarts the descent onto the haunches.
        if (age >= sleepAfter)
        {
            float progress = Math.Min((age - sleepAfter) / Duration(Act.Sleep), 1);
            return new(Ground, Animate(new(Act.Sleep, age, progress, heading,
                ReducedMotion: reduced, Seated: 1, Resting: 0)), 0);
        }
        var pose = Preview(Act.Sit, age, heading);
        float sit = Math.Min(age / Duration(Act.Sit), 1);
        float drowsy = Ease(1 - (sleepAfter - age) / .6f);
        float alert = reduced ? 0 : 1 - drowsy;
        return new(Ground, pose with
        {
            ReducedMotion = reduced, Progress = sit, Seated = seated ? 1 : Ease(sit / .12f), Resting = 0,
            Drowsiness = drowsy, Blink = Math.Max(pose.Blink, drowsy), Gaze = pose.Gaze * alert,
            Turn = pose.Turn * alert, Twitch = pose.Twitch * alert
        }, 0);
    }

    FollowerFrame Emerge()
    {
        // Reverse an interrupted sit from its current height. A request
        // halfway through the doorway reverses from its real contact.
        float wake = reduced ? 0 : homePose.Action switch
        {
            Act.Sleep => .46f,
            Act.Sit => .2f,
            _ => 0
        };
        if (elapsed < wake)
        {
            float t = elapsed / wake;
            float remaining = 1 - Ease(t);
            float heading = homePose.Heading * remaining;
            if (homePose.Action == Act.Sit)
                return new(Ground, homePose with
                {
                    Time = homePose.Time + elapsed, Progress = homePose.Progress * remaining,
                    Heading = heading, Seated = homePose.Seated * remaining, Blink = homePose.Blink * remaining,
                    Drowsiness = homePose.Drowsiness * remaining,
                    Gaze = homePose.Gaze * remaining, Turn = homePose.Turn * remaining
                }, 0);
            return new(Ground, Animate(new(Act.Wake, homePose.Time + elapsed, t, heading,
                Seated: remaining, Resting: 0)), 0);
        }
        float distance = Vector2.Distance(departure, goal) / unit;
        float initial = wake == 0 ? homePose.Heading : 0;
        float duration = reduced ? .3f : (.18f + distance / 130) / MathF.Sqrt(traits.Speed);
        if (!reduced)
        {
            // Allow time to turn in place when interrupted halfway across the
            // lip. Smoothstep's peak angular speed is 1.5 times its average.
            float target = -facing * CrossingAngle(distance);
            duration = Math.Max(duration, Math.Abs(target - initial) / (8 * .45f));
            duration = Math.Max(duration, Math.Abs(target) / (8 * .34f));
        }
        if (elapsed - wake < duration)
            return CrossStep(departure, goal, duration, elapsed - wake, initial);
        Ground = goal;
        SetDepth(0);
        Stop();
        return new(Ground, new Pose(Act.Idle, ReducedMotion: reduced), 0);
    }

    static float CrossingAngle(float distance) => 1.27f * Math.Min(1, distance / 40);

    FollowerFrame CrossStep(Vector2 from, Vector2 to, float duration, float time, float initialHeading)
    {
        float t = time / duration, u = Ease(t);
        float direction = Leaving ? -facing : facing;
        float distance = Vector2.Distance(from, to) / unit;
        float speed = distance * 6 * t * (1 - t) / duration;
        float phase = MathF.Tau * (distance * u / Stride(Act.Walk) % 1);
        Ground = Vector2.Lerp(from, to, u);
        float heading = 0, lift = 0;
        var mode = TravelMode.Ground;
        Act action = Act.Walk;
        if (!reduced)
        {
            float stride = Math.Min(1, distance / 40);
            heading = (initialHeading + (direction * CrossingAngle(distance) - initialHeading) * Ease(t / .45f))
                * Ease((1 - t) / .34f);
            float arc = 4 * t * (1 - t) * stride;
            var travel = traits.Travel;
            if (travel is TravelMode.Fly or TravelMode.Hop)
            {
                mode = travel;
                lift = arc;
                if (travel == TravelMode.Fly) phase = MathF.Tau * (t * 3 % 1);
                else action = Act.Jump;
            }
            float rise = pet switch
            {
                Species.Bird or Species.Finch or Species.Aviator => 14,
                Species.Bean or Species.Rabbit => 11,
                Species.Mouse or Species.Fox or Species.Dog => 6,
                Species.Octopus => 1.5f,
                _ => 3
            };
            Ground -= Vector2.UnitY * (unit * rise * arc);
        }
        SetDepth(Ease(1 - MathF.Abs(Ground.X - Door.X) / (34 * unit)));
        var pose = new Pose(action, time, t, heading, phase, speed,
            Direction: direction, ReducedMotion: reduced, Lift: lift, Travel: mode);
        return new(Ground, Animate(pose), 0);
    }

    void SetDepth(float depth)
    {
        float before = Inside;
        Inside = depth;
        if (before == 0 && depth > 0) Sound?.Invoke(SoundCue.Enter);
        if (before > 0 && depth == 0) Sound?.Invoke(SoundCue.Exit);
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
        if (reduced) pose = pose with { Twitch = 0, Gaze = 0 };
        return new(Ground, pose, 0);
    }
}
