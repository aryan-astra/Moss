namespace Moss.Core;

/// <summary>Shared timing for desktop reactions, the studio and tray demonstrations.</summary>
public static class Choreography
{
    public static float Duration(Act action) => action switch
    {
        Act.Idle => 3.2f,
        Act.Walk => 2f,
        Act.Run or Act.Drag => 1.6f,
        Act.Bound => 1.2f,
        Act.Sit => 3f,
        Act.Busy => 1.8f,
        Act.Lie => 3.2f,
        Act.Sleep => 4.8f,
        Act.Wake => .8f,
        Act.Stretch => 2.35f,
        Act.Left or Act.Right => .38f,
        Act.Both => .46f,
        Act.Roll => .64f,
        Act.Purr => 1.56f,
        Act.Tumble => .84f,
        Act.Speak => .66f,
        Act.Dance => 3.4f,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    public static Pose Preview(Act action, float seconds, float heading)
    {
        float t = MathF.Max(0, seconds);
        float cycle = t / Duration(action);
        float progress = cycle - MathF.Floor(cycle);
        int steps = action switch
        {
            Act.Walk => 4,
            Act.Run => 5,
            Act.Bound => 4,
            Act.Drag => 3,
            _ => 0
        };
        float phase = (progress * steps % 1) * MathF.Tau;
        float speed = steps * Stride(action) / Duration(action);
        float gaze = .22f * MathF.Sin(2.2f * t) + .13f * MathF.Sin(3.5f * t);
        return Animate(new Pose(action, t, progress, heading, phase, speed,
            Turn: steps == 0 ? 0 : gaze * .45f, Gaze: gaze, Direction: action == Act.Left ? -1 : 1));
    }

    internal static float Stride(Act gait) => gait switch
    {
        Act.Run => 96,
        Act.Bound => 140,
        _ => 60
    };

    // A short closing stroke and a slower opening, with an occasional double blink.
    internal static Pose Animate(Pose pose)
    {
        float eye = pose.Time % 9.7f;
        float ear = pose.Time % 5.3f;
        float blink = pose.Action switch
        {
            Act.Sleep => 1,
            Act.Wake => 1 - Ease(pose.Progress / .43f),
            _ => Pulse(eye - 1.7f) + Pulse(eye - 2f) + Pulse(eye - 5.6f) + Pulse(eye - 8.4f)
        };
        float twitch = pose.ReducedMotion ? 0 : Pulse(ear - .9f) + .5f * Pulse(ear - 1.15f) + Pulse(ear - 4.2f);
        return pose with { Blink = blink, Twitch = twitch };

        static float Pulse(float t) => Ease(t / .065f) * Ease((.2f - t) / .135f);
    }

    internal static float Ease(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
