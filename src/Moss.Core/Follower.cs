using System.Numerics;
using static Moss.Core.Choreography;

namespace Moss.Core;

/// <summary>Advances the companion from physical screen coordinates and elapsed seconds.</summary>
public sealed class Follower
{
    // Body and velocity stay in screen space across DPI changes. Only strides and
    // pointer gestures are measured in model and logical units, respectively.
    private Vector2 _body, _velocity, _previous, _restPoint, _pressPoint;
    private float _heading, _turn, _gaze, _phase, _speed;
    private bool _placed;
    private double _clock;

    private Act _action, _gait;
    private float _age, _idle, _still, _hold, _direction = 1;
    private bool _timed, _demo;
    private Buttons _held;
    private int _nextRoll;
    private Shake _shake;

    public void Reset()
    {
        _placed = _timed = _demo = false;
        _clock = _nextRoll = 0;
        _age = _idle = _still = _hold = _turn = _gaze = _phase = _speed = 0;
        _velocity = default;
        _direction = 1;
        _action = _gait = Act.Idle;
        _held = Buttons.None;
        _shake = default;
    }

    public void Play(Act action)
    {
        Start(action);
        _demo = true;
    }

    public FollowerFrame Step(PointerSample input, Preferences options, float dt, float dpiScale = 1)
    {
        dt = float.IsFinite(dt) ? Math.Clamp(dt, 0, .25f) : 0;
        float dpi = float.IsFinite(dpiScale) ? Math.Clamp(dpiScale, .5f, 8) : 1;
        float scale = Math.Clamp(options.Size, 48, 160) * .01f * dpi;
        float gap = Math.Clamp(options.Gap, 0, 80) * dpi;
        // Long ears, a curled tail and outstretched feet can extend beyond
        // the usual 56-unit body radius. Keep a little travel in the gap
        // control even at its closest settings.
        float reach = options.Pet switch
        {
            Species.Rabbit or Species.Fox => 80,
            Species.Cat or Species.Axolotl or Species.Octopus => 74,
            _ => 70
        };
        float radius = MathF.Max(56 * scale + gap, reach * scale + gap * .25f);
        if (!_placed)
        {
            _previous = _restPoint = input.Position;
            _body = _previous - new Vector2(.8f, .6f) * radius;
            _heading = MathF.Atan2(.8f, .6f);
            _placed = true;
        }

        _clock += dt;
        _age += dt;
        Vector2 travel = input.Position - _previous;
        bool moved = Vector2.DistanceSquared(input.Position, _restPoint) > 2.25f * dpi * dpi;
        if (moved) _restPoint = input.Position;
        React(input, travel / dpi, moved, dt, dpi, options.ReducedMotion);
        _still = moved || (input.Held | input.Pressed) != Buttons.None || _gait != Act.Idle ? 0 : _still + dt;

        float response = Math.Clamp(options.Speed, 40, 200) * .01f;
        float distance = Follow(travel, radius, scale, response, dt, options.ReducedMotion);
        _previous = input.Position;

        // While the paws are pinned, actual hind-foot travel comes from the mouse.
        bool dragging = _action == Act.Drag && !_demo;
        float units = (dragging ? travel.Length() : distance) / scale;
        _speed = dt > 0 ? units / dt : 0;
        _gait = Gait(_speed, options.ReducedMotion);
        float strides = units / Stride(dragging ? Act.Drag : _gait);
        _phase = (_phase + MathF.Min(strides, 6.5f * dt) * MathF.Tau) % MathF.Tau;

        _idle = moved || _timed || input.Busy || _gait != Act.Idle ? 0 : _idle + dt;
        if (!_timed)
        {
            Act next = dragging ? Act.Drag : input.Busy ? Act.Busy : _gait != Act.Idle ? _gait : Rest(_idle);
            if (next != _action)
            {
                _action = next;
                _age = 0;
            }
        }

        float progress = _age / Duration(_action);
        if (_action is Act.Sit or Act.Lie or Act.Sleep || _timed)
            progress = MathF.Min(progress, 1);
        else
            progress -= MathF.Floor(progress);

        Pose pose = _demo ? Preview(_action, _age, _heading) :
            new Pose(_action, (float)_clock, progress, _heading, _phase, _speed, _turn, _gaze, Direction: _direction);
        pose = Animate(pose with { Time = (float)_clock, ReducedMotion = options.ReducedMotion });
        float contact = _action switch
        {
            Act.Drag => 1,
            Act.Left or Act.Right or Act.Both => Ease(progress / .25f) * Ease((.95f - progress) / .4f),
            _ => 0
        };
        return new(_body + Vector2.UnitY * (40 * scale), pose, contact);
    }

    private static Act Rest(float seconds)
    {
        if (seconds < 2) return Act.Idle;
        if (seconds < 8) return Act.Sit;
        seconds -= 8 + Duration(Act.Stretch);
        if (seconds < 0) return Act.Stretch;
        return seconds < 8 ? Act.Lie : Act.Sleep;
    }

    private Act Gait(float speed, bool reduced)
    {
        // Cross each threshold at different speeds on acceleration and braking.
        if (speed < (_gait == Act.Idle ? 12 : 6)) return Act.Idle;
        if (!reduced && speed > (_gait == Act.Bound ? 355 : 395)) return Act.Bound;
        return speed > (_gait is Act.Run or Act.Bound ? 150 : 175) ? Act.Run : Act.Walk;
    }

    private float Follow(Vector2 travel, float radius, float scale, float response, float dt, bool reduced)
    {
        if (dt <= 0) return 0;
        // Interpolate sparse pointer samples, so corners and turn rates remain
        // consistent across monitor refresh rates and idle tick intervals.
        int count = (int)MathF.Ceiling(dt * 120);
        float h = dt / count;
        float spring = (reduced ? 13 : 19) * response;
        float decay = MathF.Exp(-spring * h);
        float turnLimit = (reduced ? 6 : 12) * h;
        float damping = 1 - MathF.Exp(-12 * h);
        float settle = Ease((_still - .9f) / .65f);
        float distance = 0;
        for (int i = 1; i <= count; ++i)
        {
            Vector2 to = _previous + travel * ((float)i / count) - _body;
            float length = to.Length();
            Vector2 normal = length > scale ? to / length : new(MathF.Sin(_heading), MathF.Cos(_heading));
            float error = length - radius;
            // Let the pointer pass through on reversal instead of continually
            // backing away. Restore the full clearance when it comes to rest.
            if (error < 0 && Vector2.Dot(travel, normal) < 0) error = 0;
            if (MathF.Abs(error) < .015f * scale && _velocity.LengthSquared() < .04f * scale * scale)
            {
                error = 0;
                _velocity = default;
            }
            Vector2 offset = normal * MathF.Min(error, 120 * scale + .22f * length);

            // Exact critically damped spring over this substep, targeting the
            // nearest point on the clearance circle. No snap at the end of travel.
            Vector2 impulse = _velocity - spring * offset;
            Vector2 step = (1 - decay) * offset + h * decay * impulse;
            _velocity = decay * (_velocity - spring * h * impulse);
            _body += step;
            distance += step.Length();

            // Look up at the viewer before sitting. Interpolate angular errors
            // so directly upward travel stays continuous at the +/- pi seam.
            float aim = MathF.Atan2(normal.X, normal.Y);
            float errorAngle = (1 - settle) * MathF.IEEERemainder(aim - _heading, MathF.Tau) - settle * _heading;
            float yaw = Math.Clamp(errorAngle * damping, -turnLimit, turnLimit);
            _heading = MathF.IEEERemainder(_heading + yaw, MathF.Tau);
            _turn += (yaw / turnLimit - _turn) * damping;
            float glance = reduced ? 0 : settle * (.18f * normal.X + .12f * MathF.Sin(1.8f * (float)_clock));
            _gaze += (Math.Clamp(errorAngle * 1.4f + glance, -1, 1) - _gaze) * damping;
        }
        return distance;
    }

    private void Start(Act action, float direction = 1, float progress = 0)
    {
        _action = action;
        _age = Duration(action) * progress;
        _direction = direction;
        _timed = true;
        _demo = false;
        _nextRoll = 0;
        _idle = 0;
    }

    private void React(PointerSample input, Vector2 delta, bool moved, float dt, float dpi, bool reduced)
    {
        if (_timed && _age >= Duration(_action))
        {
            if (_nextRoll != 0 && !reduced) Start(Act.Roll, _nextRoll);
            else
            {
                _timed = _demo = false;
                _action = Act.Idle;
                _age = 0;
            }
        }

        Buttons pressed = input.Pressed | (input.Held & ~_held);
        _held = input.Held;
        if (_action == Act.Drag && !_demo && _held != Buttons.None) return;
        if (pressed != Buttons.None)
        {
            _shake = default;
            _pressPoint = input.Position;
            _hold = 0;
            Act paw = (pressed | _held) switch
            {
                Buttons.Left => Act.Left,
                Buttons.Right => Act.Right,
                _ => Act.Both
            };
            Start(paw, paw == Act.Left ? -1 : 1);
        }
        else if (_held != Buttons.None)
        {
            _hold += dt;
            if (_hold >= .22f || Vector2.DistanceSquared(_pressPoint, input.Position) >= 16 * dpi * dpi)
            {
                if (_action != Act.Drag) _age = 0;
                _timed = _demo = false;
                _action = Act.Drag;
            }
        }
        else if (_action == Act.Drag && !_demo)
            Start(Act.Both, progress: .55f);
        else if (input.Wheel != 0 && !reduced)
        {
            // Finish each turn before changing direction. Coalesce high-resolution
            // wheel ticks to at most one additional revolution.
            if (_action == Act.Roll) _nextRoll = Math.Sign(input.Wheel);
            else Start(Act.Roll, Math.Sign(input.Wheel));
        }
        else if (input.Volume && _action != Act.Speak)
            Start(Act.Speak);
        else if (!_timed && _action is Act.Lie or Act.Sleep && (moved || input.Busy))
            Start(Act.Wake);
        else if (!_timed && !input.Busy && !reduced)
        {
            if (_shake.Sample(delta, dt) is Act reaction)
                Start(reaction, delta.X < 0 ? -1 : 1);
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
            _age += dt;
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
                _age = dt;
                _stroke = default;
            }
            _stroke += delta;
            return null;
        }
    }
}
