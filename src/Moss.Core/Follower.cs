using System.Drawing;
using System.Numerics;
using static Moss.Core.Choreography;

namespace Moss.Core;

/// <summary>Advances the companion from physical screen coordinates and elapsed seconds.</summary>
public sealed class Follower(int? seed = null)
{
    private const float DrawingScale = 2.36f;
    private const float NodAt = 14.4f, SleepAt = 15;
    private readonly Random _random = seed is int value ? new(value) : Random.Shared;
    // Body and velocity stay in screen space across DPI changes. Only strides and
    // pointer gestures are measured in model and logical units, respectively.
    private Vector2 _body, _velocity, _previous, _restPoint, _pressPoint, _sinceStart;
    private Vector2 _trail;
    private float _heading, _course, _turn, _tailTurn, _gaze, _phase, _speed;
    private float _drive, _travelWeight, _sitWeight, _restWeight, _wakeBlink;
    private float _air, _wingPhase, _glide;
    private bool _placed, _resuming, _ignoreHeld;
    private double _clock;

    private Act _action, _gait;
    private float _age, _idle, _still, _hold, _direction = 1;
    private bool _timed, _demo, _wiggling;
    private Buttons _held;
    private readonly Queue<Act> _presses = new(2);
    private bool _pulling;
    private float _grip, _support, _gripHeading, _overhead;
    private float _releaseStep = 1;
    private Vector2 _gripOffset;
    private int _nextRoll;
    private float _flick, _sitAfter, _approach;
    private Act? _seated, _standing;
    private bool _yawn;
    private Shake _shake;

    public bool Playing => _demo;
    // A reach can touch its target without moving the whole desktop window.
    // Only a drag or an explicitly held object should pull the body along.
    public float Grip => Ease(_grip);
    public Vector2 GripPoint => _body + _gripOffset;

    public void Reset()
    {
        _placed = _timed = _demo = _wiggling = _resuming = _ignoreHeld = false;
        _clock = _nextRoll = 0;
        _age = _idle = _still = _hold = _turn = _tailTurn = _gaze = _phase = _speed = _flick = _approach = 0;
        _velocity = default;
        _air = _wingPhase = _glide = 0;
        _drive = _travelWeight = _sitWeight = _restWeight = _wakeBlink = 0;
        _direction = 1;
        _action = _gait = Act.Idle;
        _held = Buttons.None;
        ReleaseGrip();
        _shake = default;
    }

    /// <summary>Rejoin the cursor from the last rendered ground point of an excursion.</summary>
    public void Resume(Vector2 ground, float scale, bool ignoreHeld = true)
    {
        double time = _clock;
        Reset();
        _clock = time;
        _body = ground - Vector2.UnitY * (40 * scale);
        _resuming = true;
        _ignoreHeld = ignoreHeld;
    }

    public void Play(Act action)
    {
        ReleaseGrip();
        Start(action);
        _demo = true;
    }

    private void ReleaseGrip()
    {
        _presses.Clear();
        _pulling = false;
        _grip = _support = _overhead = 0;
        _releaseStep = 1;
        _gripOffset = default;
    }

    public FollowerFrame Step(PointerSample input, Preferences options, float dt, float dpiScale = 1) =>
        Step(input, options, dt, dpiScale, null);

    // A captured object uses the normal click-to-grab timing, but the paws
    // should meet it even if the hand stays still. Keep this local to the
    // animation so the consumed press never reaches another desktop target.
    internal FollowerFrame HoldAt(Vector2 target, Preferences options, float dt, float dpiScale, Rectangle display) =>
        Step(new(target, Buttons.Left), options, dt, dpiScale, display);

    private FollowerFrame Step(PointerSample input, Preferences options, float dt, float dpiScale, Rectangle? gripDisplay)
    {
        dt = float.IsFinite(dt) ? Math.Clamp(dt, 0, .25f) : 0;
        float dpi = float.IsFinite(dpiScale) ? Math.Clamp(dpiScale, .5f, 8) : 1;
        var pet = Personality.For(options);
        float scale = Math.Clamp(options.Size, 36, 160) * .01f * dpi;
        float gap = Math.Clamp(options.Gap, 0, 80) * dpi;
        // Long ears, a curled tail and outstretched feet can extend beyond
        // the usual 56-unit body radius. Keep a little travel in the gap
        // control even at its closest settings.
        float reach = options.Pet switch
        {
            // Midnight and the Sphynx sweep the tips of their ears past
            // the pointer when turning. The dogs curl a long tail at rest.
            Species.BlackCat when options.Guest && options.Breed == null => 83,
            Species.Cat when options.Breed == "sphynx" => 83,
            Species.Dog when options.Breed is "collie" or "retriever" => 74,
            Species.Rabbit or Species.Fox => 80,
            Species.Cat or Species.BlackCat or Species.Bean or Species.Octopus or Species.Mouse => 74,
            _ => 70
        };
        float radius = input.Toy ? 32 * scale + 8 * dpi : MathF.Max(56 * scale + gap, reach * scale + gap * .25f);
        if (!_placed)
        {
            _previous = _restPoint = _trail = input.Position;
            if (_resuming) dt = 0; // No travel occurred between the two renderers.
            else _body = _previous - new Vector2(.8f, .6f) * radius;
            _course = _heading = MathF.Atan2(_previous.X - _body.X, _previous.Y - _body.Y);
            _resuming = false;
            _placed = true;
        }
        float ceiling = 0;
        if (gripDisplay is Rectangle display)
        {
            // Catch a high object from below with the body toward screen
            // center. Ease back into the ordinary drag as it descends.
            float high = Ease((100 - (input.Position.Y - display.Top) / scale) / 60);
            ceiling = input.Position.X < display.Left + display.Width * .5f ? -high : high;
            _ignoreHeld = false;
        }
        if (_ignoreHeld)
        {
            _ignoreHeld = input.Held != Buttons.None;
            input = input with { Held = Buttons.None, Pressed = Buttons.None };
        }

        // Retiming a gesture must not slow steering, planted feet or input.
        float animationDt = dt * (Math.Clamp(options.Tempo, 50, 150) * .01f);
        _clock += animationDt;
        if (!_demo && PawStrike)
        {
            // Even a short tap between slow frames must show a full reach.
            // Compress the recovery on a double click, never the impact.
            float duration = Duration(_action);
            bool reaching = _age < .25f * duration;
            _age += MathF.Max(dt, animationDt) * (_presses.Count == 0 ? 1 : 2.2f);
            if (reaching) _age = MathF.Min(_age, .45f * duration);
            if (_presses.Count != 0 && _age >= .89f * duration) Strike(_presses.Dequeue());
            else if (_presses.Count == 0 && input.Held != Buttons.None)
                _age = MathF.Min(_age, .55f * duration);
        }
        else if (!_demo && _timed && _action == Act.Wake)
            _age += animationDt * Duration(Act.Wake) / (.65f * DefaultTempo);
        else _age += animationDt;
        bool moved = Vector2.DistanceSquared(input.Position, _restPoint) > 2.25f * dpi * dpi;
        if (moved) _restPoint = input.Position;
        // At small sizes even a single pixel of mouse jitter can accelerate
        // the spring into a walk. Keep the same dead zone for motion and rest.
        else if (_still > .4f && !input.Toy && (input.Held | input.Pressed) == Buttons.None)
            input = input with { Position = _restPoint };
        Vector2 travel = input.Position - _previous;
        React(input, travel / dpi, moved, dt, dpi, options, pet);
        if (gripDisplay.HasValue && _action == Act.Drag) _pulling = true;
        if (!input.Toy && !_timed && !input.Busy && !options.ReducedMotion && _held == Buttons.None)
            Investigate(input.Position, travel, radius, scale, dpi, dt, pet);
        // A stationary tap on a settled pet should move the limb without
        // suddenly turning the whole body away from the viewer.
        if (moved || input.Toy || _gait != Act.Idle || ceiling != 0) _still = 0;
        else if (!PawStrike && _action != Act.Drag)
        {
            if (_still <= .4f && _still + dt > .4f) _restPoint = input.Position;
            _still += dt;
        }

        // A slow hand can arrive one pixel at a time with stationary frames
        // between samples. Don't push the pet away during those brief gaps.
        if (!input.Toy && !_timed && _held == Buttons.None &&
            Vector2.Dot(travel, _previous - _body) < 0 && Vector2.Distance(_previous, _body) < radius * 1.1f)
            _approach = .18f;
        else _approach = MathF.Max(0, _approach - dt);

        bool dragging = _action == Act.Drag && !_demo;
        bool pulling = dragging && _pulling;
        Vector2 start = _body;
        float previousHeading = _heading;
        var previousGrip = GripPoint;
        if (pulling && _grip == 0)
            _gripHeading = ceiling != 0 ? _heading : MathF.Atan2(_previous.X - start.X, _previous.Y - start.Y);
        var (distance, rotation) = Follow(travel, radius, scale, dpi, dt, options, pet, !input.Toy, pulling, ceiling);
        _previous = input.Position;

        if (pulling)
        {
            // The feline rigs brace against the floor. Take the lower lip
            // of the globe so the head clears more of the screen edge.
            bool feline = options.Pet is Species.Cat or Species.BlackCat;
            float low = feline ? 7 * dpi * MathF.Abs(ceiling) : 0;
            // A pointer warp still has to go through the follower's spring.
            Vector2 reachPoint = Limit(input.Position + Vector2.UnitY * low - _body, radius + 128 * dpi);
            // Bound the hand's travel in screen space. On a reversal the
            // spring can still be moving in the opposite direction.
            float reachStep = 1050 * dpi * dt + Vector2.Distance(_body, start);
            var prior = previousGrip - _body;
            _gripOffset = _grip == 0 ? reachPoint : prior + Limit(reachPoint - prior, reachStep);
            _grip = MathF.Min(1, _grip + dt / .17f);
            AimGrip(previousHeading, options.ReducedMotion, dt, feline ? 0 : ceiling);
        }
        else
        {
            _grip = MathF.Max(0, _grip - dt / .15f);
            if (_grip == 0) _gripOffset = default;
            else _gripOffset = previousGrip - _body;
        }
        // Once attached, measure the actual grip point. This includes
        // catch-up steps if the hand already stopped after a large jump.
        Vector2 displacement = _body - start;
        // The rear feet also walk an arc when a short flick ends
        // before the animal has finished turning around its paws.
        float pivotDistance = pulling && !options.ReducedMotion ? rotation * 24 : 0;
        if (pulling)
        {
            displacement = _grip == 1 ? GripPoint - previousGrip : travel;
            distance = MathF.Max(displacement.Length(), pivotDistance * scale);
        }
        float units = distance / scale;
        float speed = dt > 0 ? units / dt : 0;
        // A high refresh display may see several identical pointer
        // samples per pixel. Smooth the leg extension, never the anchor.
        _speed = pulling ? _speed + (speed - _speed) * (1 - MathF.Exp(-32 * dt)) : speed;
        _gait = Gait(_speed, options, pet);
        // The paws are drawn on a foreshortened floor. Undo that
        // projection on the path itself, even as the shoulders turn.
        float depth = options.Sculpted ? Choreography.ModelDepth : .62f;
        displacement.Y /= depth;
        units = MathF.Max(displacement.Length() / scale, pivotDistance) / DrawingScale;
        // Compare current speed to a short trailing average. Saturate
        // monitor jumps before averaging so landing doesn't leave a
        // long braking pose. Weight the gait separately from cadence.
        float drive = MathF.Min(700, _speed);
        float half = 1 - MathF.Exp(-5.5f * dt);
        _drive += (drive - _drive) * half;
        // Track the midpoint of the tick so a slower display does not
        // lead acceleration. Keep some immediate extension on launch
        // so the feet can cover a sudden dash at the cadence limit.
        float drawingStride = pet.LiveStride(.6f * _drive + .4f * drive);
        _drive += (drive - _drive) * half;
        float push = options.ReducedMotion ? 0 : Math.Clamp((drive - _drive) / 210, -1, 1);
        float walking = options.ReducedMotion ? 0 : Ease(_speed / 48);
        // While the pointer crosses the clearance circle the body can stay
        // put through a half turn. Give the paws about one stride per half
        // turn, fading back to the measured path as forward steps take over.
        float turnRate = dt > 0 ? rotation / dt : 0;
        bool pivot = walking < 1 && turnRate > 1 && _still <= .4f && !options.ReducedMotion &&
            !_timed && !dragging && !input.Toy && !input.Busy &&
            pet.Travel != TravelMode.Grip && _air == 0;
        if (pivot)
        {
            units += (1 - walking) * MathF.Max(0, 8 * rotation - units);
            walking = MathF.Max(walking, .65f * Ease((turnRate - 1) / 7));
        }
        float rate = walking > _travelWeight ? 20 : 17;
        _travelWeight += (walking - _travelWeight) * (1 - MathF.Exp(-rate * dt));
        float strides = units / drawingStride;
        // Keep each planted step matched to the rig's stride. Cap only
        // impossible cadences during catch-up or a rapid drag.
        float cadence = dragging ? 6.5f : pet.Travel == TravelMode.Grip ? 3.2f : 5.5f;
        _phase = (_phase + MathF.Min(strides, cadence * dt) * MathF.Tau) % MathF.Tau;

        if (moved || _timed || dragging || input.Toy || input.Busy || _gait != Act.Idle) _idle = 0;
        else if (animationDt > 0)
        {
            if (_idle == 0) PlanRest(pet);
            _idle += animationDt / DefaultTempo;
            // A conversation still allows the pet to sit, but not to doze off.
            if (input.Speaking) _idle = Math.Min(_idle, 4);
        }
        if (!_timed)
        {
            Act next = dragging ? Act.Drag : input.Busy ? Act.Busy : _gait;
            // A pivot only changes the visible step. Keep the rest timer
            // and the eventual turn toward the viewer tied to translation.
            if (next == Act.Idle && pivot) next = Act.Walk;
            if (next == Act.Idle) (_action, _age) = Rest(options.ReducedMotion);
            else if (next != _action)
            {
                _action = next;
                _age = 0;
            }
        }

        Act visible = _action;
        float progress = _age / Duration(visible);
        // A real drag acquires its grip once. Its feet keep cycling with
        // phase, but the reaching arm must not restart on every loop.
        if (dragging) progress = Math.Clamp(_hold / GripSeconds, 0, 1);
        else if (_action is Act.Sit or Act.Lie or Act.Sleep || _timed)
            progress = MathF.Min(progress, 1);
        else
            progress -= MathF.Floor(progress);

        // Keep the body's posture continuous through a change of clip,
        // including when a click or a fast sweep interrupts a nap.
        float postureTick = animationDt / DefaultTempo;
        bool sit = visible is Act.Sit or Act.Groom or Act.Wave or Act.Yawn or Act.Sleep;
        _sitWeight = visible == Act.Wake ? 1 - progress :
            Math.Clamp(_sitWeight + (sit ? postureTick / .34f : -dt / .15f), 0, 1);
        // Only an explicit Lie demonstration can leave a low posture to unwind.
        float rest = visible == Act.Lie ? .71f : 0;
        _restWeight += Math.Clamp(rest - _restWeight, -dt / .14f, postureTick / .9f);
        Vector2 aim = (input.Position - _body) / (DrawingScale * scale);
        // Keep the last grip direction through the opening stroke, even
        // if a released toy has already flown out from under the paws.
        if (_pulling && visible is Act.Drag or Act.Both)
            aim = new Vector2(MathF.Sin(_gripHeading), MathF.Cos(_gripHeading)) * (radius / (DrawingScale * scale));
        // A fast downward pull can leave the top band within a single
        // frame. Let the shoulders follow the hands through that change.
        _overhead += Math.Clamp(MathF.Abs(ceiling) - _overhead, -dt * 9, dt * 16);
        Pose pose = _demo ? Preview(_action, _age, _heading) :
            new Pose(visible, (float)_clock, progress, _heading, _phase, _speed, _turn, _gaze, Direction: _direction,
                AimX: aim.X, AimY: aim.Y, StrideDistance: drawingStride, Push: push,
                TravelWeight: _travelWeight, Seated: Ease(_sitWeight),
                Resting: Ease(_restWeight))
            {
                TailTurn = _tailTurn,
                Overhead = visible is Act.Left or Act.Drag or Act.Both ? _overhead : 0,
                SupportPaw = visible is Act.Drag or Act.Both ? MathF.CopySign(Ease(MathF.Abs(_support)), _support) : 0
            };
        pose = Animate(pose with { Time = (float)_clock, ReducedMotion = options.ReducedMotion });
        if (!_demo && visible is Act.Sit or Act.Yawn)
        {
            // Fade ordinary blinks before the final nod so a double blink
            // cannot briefly reopen the eyes halfway to sleep.
            float blink = pose.Blink * Ease((NodAt - _idle) / .25f);
            float drowsy = Drowsiness;
            pose = pose with { Blink = MathF.Max(blink, drowsy), Drowsiness = drowsy };
        }
        else if (!_demo && visible == Act.Wake)
        {
            float drowsy = pose.Blink * _wakeBlink;
            pose = pose with { Blink = drowsy, Drowsiness = drowsy };
        }
        pose = Flight(pose, pet, dt, (start.Y - _body.Y) / scale,
            moved && !input.Toy ? travel / dpi : default);
        // Only a real flick launches the body. A toy has its own impact
        // anchor, and the Studio animation can be sampled at arbitrary times.
        if (!input.Toy && !_demo && !pose.ReducedMotion && pose.Action == Act.Pounce)
        {
            float flight = Math.Clamp((pose.Progress - .12f) / .42f, 0, 1);
            pose = pose with { Lift = 4 * flight * (1 - flight) * MathF.Min(1, pet.Leap / 108) };
        }
        float contact = _action switch
        {
            Act.Drag => 1,
            Act.Left or Act.Right or Act.Both => Ease(progress / .25f) * Ease((.95f - progress) / .4f),
            // Pin to the toy only over impact. The launch point stays still
            // while the object flies away and the paw finishes its follow-through.
            Act.Kick when input.Toy => Ease((progress - .21f) / .13f) * Ease((.61f - progress) / .13f),
            Act.Pounce when input.Toy => Ease((progress - .45f) / .18f) * Ease((.86f - progress) / .1f),
            _ => 0
        };
        var origin = _body + Vector2.UnitY * (40 * scale);
        // A pounce is part of the pursuit path. Move the painted body,
        // leaving the spring's actual ground position and shadow in place.
        if (pose.Action == Act.Pounce && pose.Lift > 0)
            origin.Y -= 28 * pose.Lift * scale;
        if (!_demo && (PawStrike || dragging) && !options.ReducedMotion)
            origin += Limit(aim * (DrawingScale * scale), 5 * scale) * contact;
        return new(origin, pose, contact, visible == Act.Both ? _releaseStep : 1);
    }

    private static Vector2 Limit(Vector2 value, float length) =>
        value.LengthSquared() > length * length ? value * (length / value.Length()) : value;

    private void AimGrip(float previousHeading, bool reduced, float dt, float overhead)
    {
        // Upright companions can raise their arms without turning their
        // backs. Follow the same angular speed limit as an ordinary pickup.
        if (overhead != 0)
        {
            float up = MathF.CopySign(2.84f, overhead);
            float goal = _heading + MathF.IEEERemainder(up - _heading, MathF.Tau) * MathF.Abs(overhead);
            float gap = MathF.IEEERemainder(goal - _gripHeading, MathF.Tau);
            float step = (reduced ? 9 : 18) * dt;
            _gripHeading = MathF.IEEERemainder(_gripHeading + Math.Clamp(gap, -step, step), MathF.Tau);
            return;
        }
        // Once aligned, turn around the anchor as one unit, even when
        // the pointer crosses the free follower's position on reversal.
        if (MathF.Abs(MathF.IEEERemainder(previousHeading - _gripHeading, MathF.Tau)) < .001f)
        {
            _gripHeading = _heading;
            return;
        }
        // At pickup the paws may already face the new course. Let the
        // torso catch up instead of pulling them back through the chest.
        float toward = MathF.IEEERemainder(_course - _gripHeading, MathF.Tau);
        float remaining = MathF.IEEERemainder(_course - _heading, MathF.Tau);
        float arc = MathF.Abs(toward) < MathF.Abs(remaining) ? toward :
            MathF.IEEERemainder(_heading - _gripHeading, MathF.Tau);
        float limit = (reduced ? 9 : 18) * Ease(2 * _grip) * dt;
        _gripHeading = MathF.IEEERemainder(_gripHeading + Math.Clamp(arc, -limit, limit), MathF.Tau);
    }

    // Cursor travel is a path across the floor, in all directions. Only
    // Excursion knows about a physical ledge and may request wall contact.
    // A flier can take off on an upward stroke or a fast horizontal run.
    private Pose Flight(Pose pose, Personality pet, float dt, float rise, Vector2 hand)
    {
        if (pet.Travel != TravelMode.Fly || pose.ReducedMotion || _demo)
        {
            _air = _glide = 0;
            return pose;
        }

        bool locomotion = pose.Action is Act.Walk or Act.Run or Act.Bound or Act.Idle;
        bool aloft = _air > 0;
        float takeoff = (aloft ? 142 : 211) * pet.Speed;
        bool ascending = rise > MathF.Max(aloft ? 36 : 54, (aloft ? .4f : .58f) * _speed) * dt;
        // A slow upward hand can pass through the cursor gap first.
        // The bird should open its wings before its body starts to follow.
        bool sweep = -hand.Y > MathF.Max(48 * dt, .62f * hand.Length());
        bool flying = locomotion && (sweep || _speed > 0 && (ascending || _speed > takeoff));
        // Carry momentum over the speed trough in a tight turn. Extend
        // the feet before the wings fold, even after a single fast flick.
        _glide = flying ? .115f : locomotion ? MathF.Max(0, _glide - dt) : 0;
        if (!aloft && !flying) return pose;
        float rate = _glide > 0 ? 5.4f : locomotion ? -4.2f : -8;
        _air = Math.Clamp(_air + rate * dt, 0, 1);
        if (_air == 0 || !locomotion) return pose;
        // Independent of pointer displacement, so a glide never freezes
        // at the top of a wingbeat. Keep the stride phase for touchdown.
        float beats = pet.Speed * (3.45f + .65f * Ease(_speed / 380));
        // Takeoff has already advanced a ground step. Hand the last
        // airborne phase to the next walking step on landing.
        _wingPhase = aloft ? (_wingPhase + MathF.Tau * beats * dt) % MathF.Tau : _phase;
        _phase = _wingPhase;
        return pose with
        {
            Travel = TravelMode.Fly, Phase = _wingPhase, Lift = Ease(_air),
            Action = pose.Action == Act.Idle ? Act.Walk : pose.Action
        };
    }

    private void PlanRest(Personality pet)
    {
        // Draw once per pause. Preserve each companion's habits without
        // changing the time it takes to fall asleep.
        _sitAfter = (1.9f + .24f * _random.NextSingle()) / MathF.Sqrt(pet.Speed);
        _seated = _random.Next(3) switch { 0 => Act.Groom, 1 => Act.Wave, _ => null };
        _standing = _random.Next(5) switch { 0 => Act.Shake, 1 => Act.Sniff, _ => null };
        _yawn = _random.Next(3) != 0;
        if (_random.Next(4) == 0) return;
        switch (pet.Habit)
        {
            case Act.Groom or Act.Wave: _seated = pet.Habit; break;
            case Act.Stretch: _seated = null; break;
            case Act.Yawn: _yawn = true; break;
            default: _standing = pet.Habit; break;
        }
    }

    private float Drowsiness => Ease((_idle - NodAt) / (SleepAt - NodAt));

    // Times are seconds at the default tempo. Sample age from the same
    // clock so a sparse tick crossing a boundary retains its overshoot.
    private (Act, float) Rest(bool reduced)
    {
        if (_idle == 0 || _idle < _sitAfter) return (Act.Idle, _idle * DefaultTempo);
        if (_idle >= SleepAt) return (Act.Sleep, (_idle - SleepAt) * DefaultTempo);
        if (reduced) return (Act.Sit, (_idle - _sitAfter) * DefaultTempo);
        if (_idle < 12)
        {
            // Fit the optional habits into the pause before stretching.
            float untilStretch = (12 - _idle) * DefaultTempo;
            if (_seated is Act seated && (untilStretch -= Duration(seated)) <= 0)
                return (seated, -untilStretch);
            if (_standing is Act standing && (untilStretch -= Duration(standing)) <= 0)
                return (standing, -untilStretch);
            return (Act.Sit, (_idle - _sitAfter) * DefaultTempo);
        }
        if (_idle < 13.3f)
            return (Act.Stretch, Duration(Act.Stretch) * ((_idle - 12) / 1.3f));
        if (_yawn && _idle >= 14)
            return (Act.Yawn, Duration(Act.Yawn) * (_idle - 14));
        return (Act.Sit, (_idle - 13.3f) * DefaultTempo);
    }

    private Act Gait(float speed, Preferences options, Personality pet)
    {
        // Cross each threshold at different speeds on acceleration and braking.
        if (speed < (_gait == Act.Idle ? 12 : 6)) return Act.Idle;
        float effort = speed / pet.Speed;
        if (options.Pet is Species.Mouse or Species.Finch or Species.Hedgehog) effort *= 1.45f;
        if (pet.Travel is TravelMode.Hop or TravelMode.Fly) effort *= 1.19f;
        if (!options.ReducedMotion && effort > (_gait == Act.Bound ? 355 : 395)) return Act.Bound;
        return effort > (_gait is Act.Run or Act.Bound ? 150 : 175) ? Act.Run : Act.Walk;
    }

    private (float Distance, float Rotation) Follow(Vector2 travel, float radius, float scale, float dpi, float dt,
        Preferences options, Personality pet, bool pointer, bool pulling, float ceiling)
    {
        if (dt <= 0) return default;
        // Interpolate sparse pointer samples, so corners and turn rates remain
        // consistent across monitor refresh rates and idle tick intervals.
        int count = (int)MathF.Ceiling(dt * 120);
        float h = dt / count;
        bool reduced = options.ReducedMotion;
        float response = Math.Clamp(options.Speed, 40, 200) * .01f * pet.Speed;
        float spring = (reduced ? 13 : pointer ? 24 : 19) * response;
        float decay = MathF.Exp(-spring * h);
        float agility = pet.Speed * (pet.Travel switch
        {
            TravelMode.Fly => .68f,
            TravelMode.Grip => .8f,
            TravelMode.Hop => .91f,
            TravelMode.Scramble => 1.18f,
            _ => 1
        });
        float turnLimit = (reduced ? 5 : 10) * agility * h;
        float damping = 1 - MathF.Exp(-16 * agility * h);
        float tailDamping = 1 - MathF.Exp(-7 * h);
        float settle = Ease((_still - .4f) / .48f);
        float lead = (pulling ? 7 : 13) * scale;
        if (settle == 1)
        {
            // A tiny movement after a pause must not revive the old course.
            _trail = _previous;
            _course = 0;
        }
        float distance = 0, rotation = 0;
        for (int i = 1; i <= count; ++i)
        {
            // Use the midpoint of each interval for the spring. Aiming at
            // the endpoint moves a slower display half a sample ahead.
            Vector2 target = _previous + travel * ((i - .5f) / count);
            Vector2 to = target - _body;
            float length = to.Length();
            Vector2 normal = length > scale ? to / length : new(MathF.Sin(_heading), MathF.Cos(_heading));
            float error = length - radius;
            // Let the pointer pass through on reversal instead of continually
            // backing away. Restore the full clearance when it comes to rest.
            if (_wiggling || error < 0 && (_approach > 0 || Vector2.Dot(travel, normal) < 0)) error = 0;
            if (MathF.Abs(error) < .015f * scale && _velocity.LengthSquared() < .04f * scale * scale)
            {
                error = 0;
                _velocity = default;
            }
            float range = Math.Clamp(125 * dpi + .16f * length, 0, 520 * dpi);
            Vector2 offset = normal * Math.Clamp(error, -range, range);

            // Exact critically damped spring over this substep, targeting the
            // nearest point on the clearance circle. No snap at the end of travel.
            Vector2 impulse = _velocity - spring * offset;
            Vector2 step = (1 - decay) * offset + h * decay * impulse;
            Vector2 next = decay * (_velocity - spring * h * impulse);
            // A monitor-sized warp should build speed over several frames.
            // Limit the drive impulse while retaining full spring braking.
            Vector2 delta = next - _velocity;
            float push = (8000 * dpi + MathF.Min(length * 8, 16000 * dpi)) * response * h;
            if (delta.LengthSquared() > push * push && Vector2.Dot(delta, next) > 0)
            {
                float weight = push / delta.Length();
                step = Vector2.Lerp(_velocity * h, step, weight);
                next = _velocity + delta * weight;
            }
            if (pointer)
            {
                // Limit a local dash to the length the drawn legs can cover.
                // Long crossings earn extra speed as the gap opens up.
                float cruise = 238 * DrawingScale * scale * response;
                float cap = cruise + 6 * MathF.Max(0, error - 40 * DrawingScale * scale);
                if (next.LengthSquared() > cap * cap)
                {
                    next = Limit(next, cap);
                    step = (_velocity + next) * (.5f * h);
                }
            }
            _velocity = next;
            _body += step;
            distance += step.Length();

            // Measure direction over a short piece of the pointer path,
            // independently of the clearance circle. Turn into a reversal
            // before the hand crosses the body, ignoring tiny corrections.
            Vector2 end = _previous + travel * ((float)i / count);
            Vector2 steer = end - _trail;
            if (steer.LengthSquared() > lead * lead)
            {
                _course = MathF.Atan2(steer.X, steer.Y);
                _trail = end - Vector2.Normalize(steer) * lead;
            }
            float aim = pointer || pulling ? _course : MathF.Atan2(normal.X, normal.Y);
            if (ceiling != 0)
            {
                float reach = options.Pet is Species.Cat or Species.BlackCat ? 2.05f : .52f;
                aim += MathF.IEEERemainder(MathF.CopySign(reach, ceiling) - aim, MathF.Tau) * MathF.Abs(ceiling);
            }
            // Side-to-side turns show the face even if a small upward
            // component would make turning through the back slightly shorter.
            float arc = aim - _heading;
            if (MathF.Abs(aim) > 2 || MathF.Abs(_heading) > 2)
                arc = MathF.IEEERemainder(arc, MathF.Tau);
            // At an exact reversal either arc is equally short. Stay on
            // the turning side instead of flipping on noisy one-pixel input.
            if (MathF.Abs(arc) > MathF.PI - .14f && MathF.Abs(_turn) > .18f)
                arc = MathF.CopySign(MathF.Abs(arc), _turn);
            float errorAngle = _wiggling ? -_heading : (1 - settle) * arc - settle * _heading;
            float yaw = Math.Clamp(errorAngle * damping, -turnLimit, turnLimit);
            if (pulling)
            {
                // In profile a small turn on screen becomes a much larger
                // turn on the foreshortened floor. Limit that swing around
                // the planted front paws as well as the screen heading.
                float depth = options.Sculpted ? ModelDepth : .62f;
                float side = MathF.Sin(_heading + .5f * yaw);
                float floorLimit = 1.4f * turnLimit * (1 - (1 - depth * depth) * side * side) / depth;
                yaw = Math.Clamp(yaw, -floorLimit, floorLimit);
            }
            rotation += MathF.Abs(yaw);
            _heading = MathF.IEEERemainder(_heading + yaw, MathF.Tau);
            _turn += (yaw / turnLimit - _turn) * damping;
            // Delay the tip in simulation time, independent of draw rate.
            // Filtering signed steering also avoids a seam at +/- pi.
            _tailTurn = reduced ? 0 : _tailTurn + (_turn - _tailTurn) * tailDamping;
            float glance = reduced ? 0 : settle * (.18f * normal.X + .12f * MathF.Sin(1.8f * (float)_clock));
            _gaze += (Math.Clamp(errorAngle * 1.4f + glance, -1, 1) - _gaze) * damping;
        }
        return (distance, rotation);
    }

    private void Start(Act action, float direction = 1, float progress = 0)
    {
        // A quick release should unwind just the second paw's actual reach.
        if (action != Act.Both || _action != Act.Drag) _support = 0;
        _releaseStep = 1;
        _action = action;
        _age = Duration(action) * progress;
        _direction = direction;
        _sinceStart = default;
        _shake = default;
        _flick = 0;
        _timed = true;
        _demo = _wiggling = false;
        _nextRoll = 0;
        _idle = 0;
    }

    private void Investigate(Vector2 pointer, Vector2 travel, float radius, float scale, float dpi, float dt, Personality pet)
    {
        // A slow pass through the fur invites a sniff. A sharp outward flick
        // invites a pounce only after the cursor actually comes to rest.
        float range = Vector2.Distance(pointer, _body);
        float speed = dt > 0 ? travel.Length() / (dpi * dt) : 0;
        // Reversing through a moving companion is a turn. Reserve a
        // curious sniff for an intentional close approach to a resting pet.
        if (pet.Travel == TravelMode.Fly && (_air > 0 || speed > 250)) return;
        if (_speed < 45 && range < 23 * scale && Vector2.Distance(_previous, _body) >= 23 * scale && speed < 380)
            Start(Act.Sniff);
        else if (range > radius + 58 * dpi && speed > 1050 && Vector2.Dot(travel, pointer - _body) > 0)
            _flick = .18f;
        else if (_flick > 0 && speed < 60 && range > radius + 24 * dpi && range < radius + 320 * dpi)
            Start(pet.Travel switch
            {
                TravelMode.Grip => Act.Sniff,
                _ when pet.Habit == Act.Tumble => Act.Tumble,
                _ when pet.Leap < 50 => pet.Habit == Act.Shake ? Act.Shake : Act.Sniff,
                _ => Act.Pounce
            });
    }

    private bool PawStrike => _action is Act.Left or Act.Right or Act.Both;

    private void Strike(Act paw) => Start(paw, paw == Act.Left ? -1 : 1, progress: .08f);

    private void React(PointerSample input, Vector2 delta, bool moved, float dt, float dpi, Preferences options, Personality pet)
    {
        bool reduced = options.ReducedMotion;
        _flick = MathF.Max(0, _flick - dt);
        _sinceStart += delta;
        // A toy changing position during its own kick must not cancel the kick.
        // Held paws stay pinned until release regardless of pointer travel.
        // The next stroke belongs to the same wiggle. Keep the reaction
        // readable unless the user actually moves on or clicks.
        float release = _wiggling ? 150 : !_demo && _action == Act.Roll ? 64 : 12;
        bool interrupt = !input.Toy && (_demo || !PawStrike)
            && (_sinceStart.LengthSquared() >= release * release || input.Busy);
        if (_timed && (interrupt || _age >= Duration(_action)))
        {
            if (!interrupt && _nextRoll != 0 && !reduced)
                Start(Act.Roll, _nextRoll, _age / Duration(Act.Roll) - 1);
            else
            {
                _timed = _demo = _wiggling = false;
                _action = Act.Idle;
                _age = 0;
            }
        }

        Buttons pressed = input.Pressed | (input.Held & ~_held);
        bool chord = (_held & input.Held & ~pressed) != 0;
        _held = input.Held;
        // The toy has already distinguished a deliberate hold from a
        // tap. Take it with both paws without a second click threshold.
        if (input.Toy && (_held & Buttons.Left) != 0)
        {
            if (_action != Act.Drag || _demo)
            {
                _presses.Clear();
                _age = _hold = _support = 0;
                _timed = _demo = _wiggling = false;
                _action = Act.Drag;
            }
            _pulling = true;
            _hold = Math.Min(1, _hold + dt);
            return;
        }
        if (_support != 0 && _held != Buttons.None)
            _support = MathF.CopySign(MathF.Max(0, MathF.Abs(_support) - dt / GripSeconds), _support);
        if (_action == Act.Drag && !_demo && _held != Buttons.None && (pressed == Buttons.None || chord))
        {
            _hold = Math.Min(1, _hold + dt);
            _pulling |= Vector2.DistanceSquared(_pressPoint, input.Position) >= 16 * dpi * dpi;
            return;
        }
        if (pressed != Buttons.None && chord && !_demo && _action is Act.Left or Act.Right)
        {
            // A second button arriving during the first stroke adds a paw
            // to that stroke. Preserve the reach, hold age and drag origin.
            float side = _action == Act.Left ? -1 : 1;
            _presses.Clear();
            Start(Act.Both, progress: _age / Duration(_action));
            _support = side;
            return;
        }
        if (pressed != Buttons.None)
        {
            _pressPoint = input.Position;
            _hold = 0;
            _pulling = false;
            Act paw = (pressed | _held) switch
            {
                Buttons.Left => Act.Left,
                Buttons.Right => Act.Right,
                _ => Act.Both
            };
            if (!chord && !_demo && PawStrike && _age < .89f * Duration(_action))
            {
                if (_presses.Count == 2) _presses.Dequeue();
                _presses.Enqueue(paw);
            }
            else
            {
                _presses.Clear();
                Strike(paw);
            }
        }
        else if (_held != Buttons.None)
        {
            _hold += dt;
            _pulling = Vector2.DistanceSquared(_pressPoint, input.Position) >= 16 * dpi * dpi;
            if (_hold >= HoldSeconds || _pulling)
            {
                _presses.Clear();
                // Keep the striking paw fully engaged. Bring its partner
                // across over the next 135 ms, even for a stationary hold.
                _support = _action switch { Act.Left => -1, Act.Right => 1, Act.Both => _support, _ => 0 };
                _age = 0;
                _timed = _demo = false;
                _action = Act.Drag;
            }
        }
        else if (_action == Act.Drag && !_demo)
        {
            // Open both paws from contact. If released during the first
            // step, unwind only the fraction of that step already taken.
            Start(Act.Both, progress: OpenPawsAt);
            _releaseStep = Ease(_hold / GripSeconds);
        }
        else if (!_demo && PawStrike && (_grip > 0 || _presses.Count > 0 || _age < Duration(_action) * .32f))
            return;
        else if (input.Wheel != 0 && !reduced)
        {
            // Finish each turn before changing direction. Coalesce high-resolution
            // wheel ticks to at most one additional revolution.
            if (_action == Act.Roll && !_demo) _nextRoll = Math.Sign(input.Wheel);
            else Start(Act.Roll, Math.Sign(input.Wheel));
        }
        else if (input.Volume && _action != Act.Speak)
            Start(Act.Speak);
        // A small nudge opens the eyes from their current drowsy state.
        // A deliberate sweep goes straight into the chase.
        else if (!_timed && (_action is Act.Sleep or Act.Yawn || _action == Act.Sit && Drowsiness > 0) &&
            (moved || input.Busy || input.Speaking) && delta.LengthSquared() < 44 * 44)
        {
            _wakeBlink = Drowsiness;
            Start(Act.Wake);
        }
        else if (!_timed && !input.Busy && !input.Toy && !reduced)
        {
            if (_shake.Sample(delta, dt) is Act reaction)
            {
                if (reaction == Act.Purr && options.Pet is not (Species.Cat or Species.BlackCat))
                    reaction = pet.Habit;
                Start(reaction, delta.X < 0 ? -1 : 1);
                _wiggling = true;
            }
        }
        else _shake = default;
    }

    private struct Shake
    {
        private Vector2 _stroke;
        private float _age;
        private int _reversals, _hard;

        public Act? Sample(Vector2 delta, float dt)
        {
            if (_age > .26f) this = default;
            float length = _stroke.Length();
            if (length >= 13 && Vector2.Dot(_stroke, delta) < -.65f * length * delta.Length())
            {
                if (length >= 65 && length > 650 * _age) ++_hard;
                if (++_reversals >= 3)
                {
                    Act action = _hard >= 2 ? Act.Tumble : Act.Purr;
                    this = default;
                    return action;
                }
                _age = 0;
                _stroke = default;
            }
            // Time a stroke from its first motion to the last sample
            // before reversal. Exclude the previous idle and next stroke.
            if (_stroke != Vector2.Zero || delta != Vector2.Zero) _age += dt;
            _stroke += delta;
            return null;
        }
    }
}
