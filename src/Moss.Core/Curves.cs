using System;

namespace Moss.Core;

// Compact easing/curve set for anticipation, impact, overshoot and settling.
// Curves map t in [0,1] to eased progress in (roughly) [0,1]; EaseOutBack may
// overshoot to ~1.1 by design. Pure functions: deterministic, no state.
public static class Curves
{
	public static float Linear(float t)
	{
		return Math.Clamp(t, 0f, 1f);
	}

	public static float SmoothStep(float t)
	{
		t = Math.Clamp(t, 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	public static float EaseInOutCubic(float t)
	{
		t = Math.Clamp(t, 0f, 1f);
		return t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) / 2f;
	}

	public static float EaseOutCubic(float t)
	{
		t = Math.Clamp(t, 0f, 1f);
		return 1f - MathF.Pow(1f - t, 3f);
	}

	public static float EaseOutBack(float t)
	{
		t = Math.Clamp(t, 0f, 1f);
		const float c1 = 1.70158f;
		const float c3 = c1 + 1f;
		return 1f + c3 * MathF.Pow(t - 1f, 3f) + c1 * MathF.Pow(t - 1f, 2f);
	}

	public static float CubicBezier(float x1, float y1, float x2, float y2, float t)
	{
		t = Math.Clamp(t, 0f, 1f);
		float u = 1f - t;
		return 3f * u * u * t * y1 + 3f * u * t * t * y2 + t * t * t;
	}
}
