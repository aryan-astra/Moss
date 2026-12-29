using System.Drawing;
using System.Numerics;
using static Moss.Core.Choreography;

namespace Moss.Core;

/// <summary>Recognizes a hand approaching, stroking or tickling the projected head.</summary>
public sealed class Affection
{
    Vector2 last, stroke;
    RectangleF restingHead;
    FollowerFrame resting;
    Act? gesture;
    int turns;
    float age, clock, still, outside, rubbing, rubTime, strokeTime, heading, gaze, direction, nearest;
    bool tracked, pressedHere, onFur;

    public bool Active { get; private set; }
    public bool Touching => gesture.HasValue;
    public bool Rubbing => gesture == Act.Pat && rubTime > 0;
    public bool Started { get; private set; }

    public void Reset()
    {
        Active = Started = tracked = pressedHere = onFur = false;
        gesture = null;
        turns = 0;
        stroke = default;
        still = outside = rubbing = rubTime = strokeTime = age = 0;
    }

    // Match the native ellipse mask at physical pixel centers.
    public static bool Contains(RectangleF head, Vector2 point) =>
        head.Width > 0 && head.Height > 0 && Inside(head, point + new Vector2(.5f), 0);

    static Vector2 Center(RectangleF head) => new(head.Left + head.Width / 2, head.Top + head.Height / 2);

    static bool Inside(RectangleF head, Vector2 point, float pad)
    {
        var radius = new Vector2(head.Width * .5f + pad, head.Height * .5f + pad);
        return ((point - Center(head)) / radius).LengthSquared() <= 1;
    }

    // A quick rub can cross both cheeks between ticks. Test the segment in
    // unit-circle coordinates only after a sample has landed on the head.
    static bool Crossed(RectangleF head, Vector2 point, Vector2 delta)
    {
        var radius = new Vector2(head.Width, head.Height) * .5f;
        var end = (point - Center(head)) / radius;
        var span = delta / radius;
        float t = Math.Clamp(Vector2.Dot(end, span) / span.LengthSquared(), 0, 1);
        return (end - span * t).LengthSquared() <= 1;
    }

    // A caller supplies the visible head from the last completed render.
    // This accounts for short pets, foreshortening and display-edge clamping.
    public bool TryStep(PointerSample sample, RectangleF head, FollowerFrame previous,
        Preferences options, float dpi, float dt, out FollowerFrame next)
    {
        Started = false;
        next = previous;
        bool down = sample.Pressed == Buttons.Left;
        bool held = sample.Held == Buttons.Left;
        bool hit = Contains(head, sample.Position);
        // Proximity can stop the walker, but never counts as a button hit.
        // In particular, a held button from another app is not a fresh press.
        if (sample.Toy || sample.Busy || sample.Volume || sample.Wheel != 0 || previous.Contact > 0 ||
            previous.Pose.Action is Act.Drag or Act.Left or Act.Right or Act.Both ||
            head.Width <= 0 || head.Height <= 0 || ((sample.Held | sample.Pressed) & ~Buttons.Left) != 0 ||
            down && !hit || held && !down && !pressedHere)
        {
            Reset();
            return false;
        }

        dt = float.IsFinite(dt) ? Math.Clamp(dt, 0, .25f) : 0;
        dpi = float.IsFinite(dpi) ? Math.Clamp(dpi, .5f, 8) : 1;
        var delta = tracked ? sample.Position - last : Vector2.Zero;
        bool fromHead = tracked && Contains(head, last);
        last = sample.Position;
        tracked = true;
        float radius = MathF.Min(head.Width, head.Height) * .5f;
        float pad = Math.Clamp(radius, 12 * dpi, 34 * dpi);
        bool nearby = Inside(head, last, pad);
        float overshoot = 2.5f * MathF.Max(10 * dpi, radius);
        bool close = Inside(head, last, overshoot) || Active && Inside(restingHead, last, overshoot);
        bool crossed = !hit && close && delta != Vector2.Zero && (fromHead || Touching || onFur) &&
            (Crossed(head, last, delta) || Active && Crossed(restingHead, last, delta));
        if (!Active)
        {
            if (!down)
            {
                if (delta == Vector2.Zero || previous.Pose.Speed > 400) return false;
                Vector2 to = Center(head) - last;
                if (!hit && !crossed && Vector2.Dot(delta, to) < .55f * delta.Length() * to.Length()) return false;
                if (!nearby && !crossed)
                {
                    // Hold the seated head in place as a slow hand approaches.
                    float reach = (options.Size * 1.25f + options.Gap) * dpi;
                    bool sleepy = previous.Pose.Action is Act.Lie or Act.Yawn or Act.Sleep ||
                        previous.Pose is { Action: Act.Sit, Drowsiness: > 0 };
                    if (!sleepy || to.Length() > reach || delta.Length() > 700 * dt * dpi) return false;
                }
            }
            Active = true;
            resting = previous;
            restingHead = head;
            nearest = Vector2.Distance(last, Center(head));
            heading = previous.Pose.Heading;
            clock = previous.Pose.Time;
            gaze = previous.Pose.Gaze;
            direction = last.X < Center(head).X ? -1 : 1;
        }

        // Sitting up can move the projected target. Give a continuing rub
        // some room around the original spot, without expanding the click area.
        bool touching = hit || crossed || Touching && (Inside(restingHead, last, .45f * pad) || Inside(head, last, .45f * pad));
        outside = touching ? 0 : outside + dt;
        still = delta == Vector2.Zero && !held ? still + dt : 0;
        float distance = Vector2.Distance(Center(restingHead), last);
        nearest = MathF.Min(nearest, distance);
        bool approaching = !Touching && (distance <= nearest + 4 * dpi || crossed || onFur && close && outside < .15f);
        // A vigorous stroke often ends a little beyond the far cheek. Let
        // the response read there, but yield instantly to a deliberate exit.
        bool finishing = Touching && close && (age < (gesture == Act.Dizzy ? .95f : .42f) || outside < .22f);
        if (!finishing && (!nearby && !approaching && !Inside(restingHead, last, pad) ||
            !Touching && still > .38f || !touching && (Touching || outside > 2.5f)))
        {
            Reset();
            return false;
        }

        float tick = dt * Math.Clamp(options.Tempo, 50, 150) * .01f;
        age += tick;
        clock += tick;
        pressedHere = held;
        rubTime = MathF.Max(0, rubTime - dt);
        if (down)
        {
            // A tap belongs to this frame even if the prior petting cycle
            // expires on the same tick. Don't inherit its stroke velocity.
            stroke = default;
            strokeTime = rubbing = rubTime = 0;
            turns = 0;
            Begin(Act.Pat);
        }
        else if (gesture != Act.Dizzy)
        {
            if (delta.X != 0) direction = MathF.Sign(delta.X);
            float unit = Math.Clamp(radius, 8 * dpi, 36 * dpi);
            if (touching && (onFur || Touching || crossed))
            {
                rubbing += delta.Length();
                if (delta != Vector2.Zero && rubbing >= .27f * unit) rubTime = .16f;
                if (!options.ReducedMotion && Wiggle(delta, dt, unit)) Begin(Act.Dizzy);
            }
            if (!Touching && hit && rubbing >= .27f * unit && age >= .045f)
                Begin(Act.Pat);
        }
        onFur = touching || onFur && close && outside < .15f;
        if (gesture is Act live && age >= Duration(live))
        {
            // The cycle can end between the outward and return strokes.
            if (held || still < .2f && close && outside < .15f) Begin(Act.Pat, renewal: true);
            else
            {
                Reset();
                return false;
            }
        }

        Pose pose = resting.Pose with { Time = clock };
        if (gesture is Act act)
        {
            float look = Math.Clamp((last.X - Center(head).X) * 2 / head.Width, -1, 1);
            gaze += (look - gaze) * (1 - MathF.Exp(-14 * dt));
            heading *= MathF.Exp(-6 * dt);
            pose = new Pose(act, clock, age / Duration(act), heading, Gaze: gaze,
                Direction: direction, ReducedMotion: options.ReducedMotion);
        }
        pose = Animate(pose);
        if (pose.Drowsiness is > 0) pose = pose with { Blink = pose.Drowsiness.Value };
        next = new(resting.Origin, pose, 0);
        return true;
    }

    void Begin(Act act, bool renewal = false)
    {
        gesture = act;
        Started = !renewal;
        age = 0;
        if (act == Act.Dizzy)
        {
            turns = 0;
            stroke = default;
            strokeTime = 0;
        }
    }

    bool Wiggle(Vector2 delta, float dt, float unit)
    {
        if (strokeTime > .22f)
        {
            stroke = default;
            strokeTime = 0;
            turns = 0;
        }
        float length = stroke.Length();
        if (length >= .36f * unit && Vector2.Dot(stroke, delta) < -.55f * length * delta.Length())
        {
            turns = length >= 5 * unit * strokeTime ? turns + 1 : 0;
            stroke = default;
            strokeTime = 0;
        }
        stroke += delta;
        strokeTime += dt;
        return turns >= 3;
    }
}
