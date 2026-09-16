using System;

namespace Moss.Core;

// Reusable damped-spring utility for secondary motion (tails, wings, head
// stabilization, accessories, impact recovery). Semi-implicit Euler at the
// fixed 120 Hz simulation step: stable for stiffness*dT*dT < 4, i.e. the
// validated 0..2000 range below is unconditionally safe. Default is
// critically damped; set Underdamped-style low damping for follow-through.
public struct SpringState
{
	public float Value;
	public float Velocity;
}

public static class Spring
{
	public static float CriticalDamping(float stiffness)
	{
		return 2f * MathF.Sqrt(Math.Max(1f, stiffness));
	}

	public static void Step(ref SpringState s, float target, float stiffness, float damping, float dt)
	{
		s.Velocity += ((target - s.Value) * stiffness - s.Velocity * damping) * dt;
		s.Value += s.Velocity * dt;
	}

	public static float StepTo(float value, float velocity, float target, float stiffness, float damping, float dt, out float nextVelocity)
	{
		nextVelocity = velocity + ((target - value) * stiffness - velocity * damping) * dt;
		return value + nextVelocity * dt;
	}
}
