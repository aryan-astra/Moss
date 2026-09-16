using System;

namespace Moss.Core;

// Small constraint framework. All helpers are stateless pure functions over
// angles (degrees) and positions, cheap enough to run per part per step.
// Angle convention: degrees, 0 = pointing down (+Y, screen coords),
// positive = clockwise. Wrap to [-180, 180] before clamping.
public static class Constraints
{
	public static float WrapDeg(float angle)
	{
		angle %= 360f;
		if (angle > 180f)
		{
			angle -= 360f;
		}
		else if (angle < -180f)
		{
			angle += 360f;
		}
		return angle;
	}

	public static float ClampAngleDeg(float angle, float minDeg, float maxDeg)
	{
		return Math.Clamp(WrapDeg(angle), minDeg, maxDeg);
	}

	// Rate-limited aim: turn toward target by at most maxStepDeg this step.
	// Gives smooth pursuit for gaze/head look-at constraints.
	public static float LookAtStep(float currentDeg, float targetDeg, float maxStepDeg)
	{
		float delta = WrapDeg(targetDeg - currentDeg);
		return currentDeg + Math.Clamp(delta, -Math.Abs(maxStepDeg), Math.Abs(maxStepDeg));
	}

	// Clamp a vector's length into [minLen, maxLen] (reach limits).
	public static System.Numerics.Vector2 ClampLength(System.Numerics.Vector2 v, float minLen, float maxLen)
	{
		float len = v.Length();
		if (len < 0.0001f)
		{
			return new System.Numerics.Vector2(0f, Math.Max(minLen, 0.0001f));
		}
		float clamped = Math.Clamp(len, minLen, maxLen);
		return v * (clamped / len);
	}

	// Feet-planting helper: counter-translate a foot by the body's vertical
	// bob delta so feet stay grounded while the body breathes/bobs.
	public static float CounterBob(float bodyBobDelta)
	{
		return -bodyBobDelta;
	}
}
