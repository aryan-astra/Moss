namespace Moss.Core;

/// <summary>Shared timing for desktop reactions, the studio and tray demonstrations.</summary>
public static class Choreography
{
    /// <summary>Peak height of an in-place jump in model units.</summary>
    public const float JumpHeight = 40;
    internal const float DefaultTempo = .8f;
    internal const float JumpSeconds = .58f;
    internal const float HoldSeconds = .22f;
    internal const float GripSeconds = .135f;
    internal const float OpenPawsAt = .55f;

    /// <summary>Authored seconds, before the user's animation tempo is applied.</summary>
    public static float Duration(Act action) => action switch
    {
        Act.Idle => 4.2f,
        Act.Walk => 2f,
        Act.Run or Act.Drag => 1.6f,
        Act.Bound => 1.2f,
        Act.Sit => 3.6f,
        Act.Busy => 2.1f,
        Act.Lie => 4f,
        Act.Sleep => 5.2f,
        Act.Wake => 1.05f,
        Act.Stretch => 2.9f,
        Act.Left or Act.Right => .42f,
        Act.Both => .46f,
        Act.Roll => .78f,
        Act.Purr => 2.2f,
        Act.Tumble => 1.1f,
        Act.Speak => 1f,
        Act.Dance => 4.8f,
        Act.Groom => 3.4f,
        Act.Sniff => 1.85f,
        Act.Wave => 2.1f,
        Act.Pounce => 1.1f,
        Act.Yawn => 2.65f,
        Act.Shake => 1.45f,
        Act.Build => 2.4f,
        Act.Jump => JumpSeconds * DefaultTempo,
        Act.Land => .48f,
        Act.Kick => .84f,
        Act.Pat => 1.6f,
        Act.Dizzy => 2.65f,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    /// <summary>Sample a companion's authored movement at any point in the preview loop.</summary>
    public static Pose Preview(Preferences options, Act action, float seconds, float heading)
    {
        var pose = Preview(action, seconds, heading);
        if (action is not (Act.Run or Act.Bound)) return pose;
        var pet = Personality.For(options);
        // Match the follower's horizontal takeoff threshold and lift rates.
        // Use the clip's own speed so seeking never depends on a prior frame.
        if (pet.Travel != TravelMode.Fly || pose.Speed <= 211 * pet.Speed) return pose;
        if (options.ReducedMotion) return pose with { ReducedMotion = true, Speed = 0 };

        float duration = Duration(action);
        float lift = Ease(pose.Progress * duration * 5.4f) * Ease((1 - pose.Progress) * duration * 4.2f);
        // Fit whole wingbeats to the loop so the last downstroke joins the next takeoff.
        float beats = MathF.Round(duration * 4.4f * pet.Speed);
        return pose with
        {
            Travel = lift > 0 ? TravelMode.Fly : TravelMode.Ground,
            Lift = lift,
            Speed = pose.Speed * lift,
            Phase = (pose.Progress * beats % 1) * MathF.Tau
        };
    }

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
        // Keep the first 100 ms for crouching and the last 120 ms for
        // absorbing the landing. Excursions use their own ballistic arcs.
        float flight = action == Act.Jump ? JumpFlight(progress) : 0;
        return Animate(new Pose(action, t, progress, heading, phase, speed,
            Turn: steps == 0 ? 0 : gaze * .45f, Gaze: gaze, Direction: action == Act.Left ? -1 : 1,
            Lift: 4 * flight * (1 - flight)));
    }

    internal static float JumpFlight(float progress) => Math.Clamp((progress * JumpSeconds - .1f) / .36f, 0, 1);

    // Vertical projection of one unit along the floor in the depth camera.
    internal const float ModelDepth = .375f;
    internal static float ModelStride(Pose pose) =>
        pose.StrideDistance > 0 ? 2.36f * pose.StrideDistance : Stride(pose.Action);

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
