using System.Numerics;
using Moss.Core;
using static System.MathF;
using static Moss.Core.Choreography;

namespace Moss.Windows;

// A desk belongs to a single focused field. Its screen may differ from
// the pointer's screen, and the taskbar can be on any edge.
internal readonly record struct WorkSurface(Rectangle Client, Rectangle Area, float Dpi)
{
    public Vector2? Seat(EditFocus edit, Vector2 pointer, float scale, Vector2? previous)
    {
        Rectangle visible = Rectangle.Intersect(Client, Area);
        float margin = 82 * scale;
        if (!(scale > 0) || visible.Width < margin * 2 || visible.Height < 164 * scale) return null;
        var left = new Vector2(visible.Left + margin, visible.Bottom - 31 * scale);
        var right = new Vector2(visible.Right - margin, left.Y);
        var avoid = edit.Caret;
        // Without caret geometry we can still avoid a small text box.
        if (avoid.IsEmpty && edit.Bounds.Height < visible.Height * .5f) avoid = edit.Bounds;
        bool Safe(Vector2 point)
        {
            var desk = new RectangleF(point.X - margin, point.Y - 129 * scale, 2 * margin, 158 * scale);
            return avoid.IsEmpty || !desk.IntersectsWith(avoid);
        }
        // A chat composer can span both bottom corners without exposing a
        // system caret. Keep the whole desk above the field in that case.
        if (!Safe(left) && !Safe(right))
        {
            float above = avoid.Top - 35 * scale;
            if (above - 129 * scale < visible.Top) return null;
            left.Y = right.Y = above;
        }
        // Never race the pointer from one corner to the next. Only a new
        // caret overlap or a moving window may displace a seated companion.
        if (previous is Vector2 spot && (spot == left || spot == right) && Safe(spot)) return spot;
        if (pointer.X < visible.Left + visible.Width * .5f) (left, right) = (right, left);
        return Safe(left) ? left : Safe(right) ? right : null;
    }
}

internal sealed class WorkAlong
{
    // Other applications contribute timing only. Vary the reach across
    // all four rows using a fixed animation independent of what was typed.
    static readonly int[] Pattern = [14, 8, 16, 20, 9, 13, 3, 10, 15, 7, 21, 17, WorkKey.Space];
    readonly WorkTaps taps = new();
    nint window;
    long epoch, serial;
    double lastEdit = double.NegativeInfinity;
    float approach, duration, phase, opening, time;
    float mouseAge, clickAge, slide;
    int stroke;
    bool leftNext, closing;
    Vector2 start, end, lastPointer;
    public bool Active { get; private set; }
    public WorkFrame Frame { get; private set; }
    public WorkSurface Surface { get; private set; }

    public void Reset()
    {
        window = 0;
        epoch = serial = 0;
        lastEdit = double.NegativeInfinity;
        Active = closing = false;
        taps.Reset();
        Frame = default;
        Surface = default;
        start = end = lastPointer = default;
    }

    public bool TryStep(EditFocus edit, WorkSurface surface, PointerSample input, Preferences options,
        FollowerFrame previous, double now, float dt, out FollowerFrame next)
    {
        next = default;
        if (!options.WorkAlong || !double.IsFinite(now))
        {
            Reset();
            return false;
        }
        bool same = edit.Confirmed && window == edit.Foreground && epoch == edit.Epoch;
        if (Active && (!same || surface.Area != Surface.Area || surface.Dpi != Surface.Dpi)) closing = true;
        if (!Active && !same)
        {
            Reset();
            if (!edit.Confirmed) return false;
            window = edit.Foreground;
            epoch = edit.Epoch;
        }
        bool pulse = !closing && edit.Recent && edit.Serial > serial;
        bool pair = pulse && now - lastEdit is >= 0 and < 1.25;
        if (pulse)
        {
            serial = edit.Serial;
            lastEdit = now;
        }
        if (!Active && (!pair || (input.Pressed | input.Held) != Buttons.None || input.Wheel != 0)) return false;

        dt = float.IsFinite(dt) ? Math.Clamp(dt, 0, .1f) : 0;
        if (now - lastEdit is < 0 or > 3.65 || input.Wheel != 0 ||
            input.Pressed != Buttons.None && !surface.Client.Contains((int)input.Position.X, (int)input.Position.Y))
            closing = true;
        float scale = options.Size * .01f * surface.Dpi;
        var goal = closing ? null : surface.Seat(edit, input.Position, scale, Active ? end : null);
        if (goal == null || Active && end != goal && opening > 0)
        {
            if (!Active || opening <= 0 || options.ReducedMotion)
            {
                Reset();
                return false;
            }
            // On blur, stop all input animation immediately. Only the
            // mechanical fold continues at the old position.
            closing = true;
            taps.Reset();
            opening = Max(0, opening - dt / .28f);
            Frame = new(opening);
            next = Seated(0, dt, false);
            return true;
        }
        var personality = Personality.For(options);
        if (!Active || goal.Value != end)
        {
            start = previous.Origin;
            if (!surface.Area.Contains((int)start.X, (int)start.Y))
                start = new(Math.Clamp(start.X, surface.Area.Left, surface.Area.Right - 1),
                    Math.Clamp(start.Y, surface.Area.Top, surface.Area.Bottom - 1));
            approach = opening = 0;
            phase = previous.Pose.Phase;
            time = previous.Pose.Time;
            lastPointer = input.Position;
            slide = 0;
            taps.Reset();
            stroke = Roster.ArtIndex(options) % Pattern.Length;
            mouseAge = clickAge = 1;
            leftNext = true;
            Active = true;
            duration = Math.Clamp(Vector2.Distance(start, goal.Value) / (1170 * personality.Speed * surface.Dpi), .24f, 1.4f);
        }
        Surface = surface;
        end = goal.Value;
        Vector2 delta = input.Position - lastPointer;
        lastPointer = input.Position;
        if (options.ReducedMotion)
        {
            taps.Reset();
            approach = 1;
            opening = 1;
            Frame = new(1);
            next = Seated(0, 0, true);
            return true;
        }
        if (approach < 1)
        {
            approach = Min(1, approach + dt / duration);
            next = Arrive(personality, scale, dt);
            return true;
        }

        opening = Min(1, opening + dt / .42f);
        mouseAge += dt;
        clickAge += dt;
        if (opening > .84f)
        {
            if (pulse)
            {
                taps.Press(new(leftNext, Pattern[stroke]), now);
                stroke = (stroke + 1) % Pattern.Length;
                leftNext = !leftNext;
                mouseAge = Max(mouseAge, .38f);
            }
            bool click = (input.Pressed & Buttons.Left) != 0;
            if (click || delta.LengthSquared() > surface.Dpi * surface.Dpi)
            {
                mouseAge = 0;
                slide = Math.Clamp(slide + delta.X / (48 * surface.Dpi), -1, 1);
                if (click) clickAge = 0;
            }
        }
        slide *= Exp(-dt * 7);
        if (Abs(slide) < .01f) slide = 0;
        float mouse = Ease((.38f - mouseAge) / .25f);
        Frame = taps.Frame(now, opening, mouse, Ease(1 - clickAge / .16f), slide);
        next = Seated(mouse * .68f + .23f * (Frame.RightTap - Frame.LeftTap), dt, false);
        return true;
    }

    FollowerFrame Arrive(Personality personality, float scale, float dt)
    {
        float t = approach;
        float strideSpeed = 6 * t * (1 - t) * Vector2.Distance(start, end) / (duration * scale);
        float stride = personality.LiveStride(strideSpeed);
        float cadence = Min(personality.Travel == TravelMode.Grip ? 3.2f : 6, strideSpeed / (2.36f * stride));
        phase = (phase + dt * cadence * Tau) % Tau;
        float settle = Ease((t - .78f) / .22f);
        float heading = Atan2(end.X - start.X, end.Y - start.Y) * (1 - settle);
        float weight = Ease(t / .16f) * (1 - settle);
        bool flight = personality.Travel == TravelMode.Fly, hop = personality.Travel == TravelMode.Hop;
        float lift = flight ? Sin(PI * t) : hop ? (.5f - .5f * Cos(phase)) * weight * .62f : 0;
        Vector2 position = Vector2.Lerp(start, end, Ease(t)) - Vector2.UnitY * (28 * scale * lift);
        var gait = hop ? Act.Bound : strideSpeed > 260 ? Act.Run : Act.Walk;
        var pose = new Pose(gait, time += dt, t, heading, phase, strideSpeed, Gaze: .25f * Sin(heading),
            Lift: lift, Travel: flight ? TravelMode.Fly : hop ? TravelMode.Hop : TravelMode.Ground,
            StrideDistance: stride, TravelWeight: weight, Seated: settle, Resting: 0);
        return new(position, Animate(pose), 0);
    }

    FollowerFrame Seated(float gaze, float dt, bool still)
    {
        var pose = new Pose(Act.Sit, time += dt, .8f, Gaze: gaze, Seated: 1, Resting: 0,
            TravelWeight: 0, ReducedMotion: still);
        return new(end, still ? pose : Animate(pose), 0);
    }
}
