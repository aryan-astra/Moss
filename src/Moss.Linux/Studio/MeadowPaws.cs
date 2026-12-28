using System.Numerics;
using Moss.Core;

namespace Moss.Linux;

// The press threshold is real time. The pickup and release use the pet's
// animation tempo, and a settled hold never loops back to the windup.
internal sealed class MeadowPaws
{
    private Vector2 aim;
    private float waiting, age, support;
    internal Act? Action { get; private set; }
    internal bool Holding { get; private set; }

    internal void Reset()
    {
        Action = null;
        Holding = false;
        waiting = age = support = 0;
    }

    internal static Act Strike(uint button) => button switch
    {
        1 => Act.Left, 3 => Act.Right, _ => Act.Both
    };

    internal void Tap(Act strike, Vector2 target)
    {
        Reset();
        Action = strike;
        aim = target;
        age = .04f;
    }

    internal void Step(Preferences options, float dt, uint button, Vector2 target)
    {
        if (Action is Act strike)
        {
            age += dt * options.Tempo * .01f;
            if (!Holding)
            {
                if (age >= Choreography.Duration(strike)) Reset();
                return;
            }
        }
        if (button == 0 || options.ReducedMotion) return;
        if (!Holding && (waiting += dt) < Choreography.HoldSeconds) return;

        float span = options is { Pet: Species.Octopus, Guest: false } ? 40 : 23;
        target /= Math.Max(1, target.Length() / span);
        if (!Holding)
        {
            Tap(Act.Both, target);
            Holding = true;
        }
        else aim = Vector2.Lerp(aim, target, 1 - MathF.Exp(-22 * dt));
        int lead = button == 1 ? -1 : button == 3 ? 1 : 0;
        support = lead * Choreography.Ease(1 - (age - .16f) / Choreography.GripSeconds);
    }

    private float SampleAge => Holding ? Math.Min(age, Choreography.OpenPawsAt * Choreography.Duration(Act.Both)) : age;

    internal void Release()
    {
        age = SampleAge;
        Holding = false;
    }

    internal Pose? Sample(Preferences options, float heading) => Action is Act strike
        ? Choreography.Preview(options, strike, SampleAge, heading) with
            { AimX = aim.X, AimY = aim.Y, SupportPaw = support }
        : null;
}
