using System;
using System.Numerics;

namespace Moss.Core;

// Gaze + expression state for the face layer. Deterministic: saccades and
// blinks derive from the advancing clock (same dt sequence in, same motion
// out), no RNG state. The driver feeds targets; the renderer reads Current.
public sealed class GazeState
{
	public Vector2 Current;

	public Vector2 Target;

	public float Pursuit = 8f;

	public float Limit = 3f;

	private float saccadeIn = 1.2f;

	private float fixX;

	private float fixY;

	public void Update(float dt, float time, Vector2 desired, float weight)
	{
		Target = desired;
		float t = 1f - MathF.Exp(-dt * Math.Max(0.5f, Pursuit));
		Current += (desired - Current) * (Math.Clamp(weight, 0f, 1f) * t);
		Current = new Vector2(
			Math.Clamp(Current.X, -Limit, Limit),
			Math.Clamp(Current.Y, -Limit, Limit));
		saccadeIn -= dt;
		if (saccadeIn <= 0f)
		{
			saccadeIn = 2.4f;
			fixX = (Hash(time) - 0.5f) * 1.6f;
			fixY = (Hash(time * 1.7f) - 0.5f) * 1.2f;
		}
	}

	public Vector2 Fixation => new Vector2(fixX, fixY);

	private static float Hash(float v)
	{
		float h = MathF.Sin(v * 12.9898f) * 43758.55f;
		return h - MathF.Floor(h);
	}
}

public sealed class ExpressionState
{
	public float EyeOpen = 1f;

	public Vector2 Pupil;

	public float MouthOpen;

	public float MouthFrown;

	public float Cheek;

	private float blinkIn = 3f;

	private float blinkT = -1f;

	public void Update(float dt, float time, float eyeTarget)
	{
		blinkIn -= dt;
		if (blinkIn <= 0f && blinkT < 0f)
		{
			blinkT = 0f;
			blinkIn = 2.8f + 3.7f * Hash(time);
		}
		float blink = 0f;
		if (blinkT >= 0f)
		{
			blinkT += dt;
			float phase = blinkT / 0.12f;
			if (phase >= 1f)
			{
				blinkT = -1f;
			}
			else
			{
				blink = MathF.Sin(phase * MathF.PI);
			}
		}
		EyeOpen = Math.Clamp(eyeTarget, 0f, 1f) * (1f - blink);
	}

	public void SetMood(float mood, float energy)
	{
		MouthFrown = Math.Clamp((0.35f - mood) * 2f, 0f, 1f);
		MouthOpen = Math.Clamp((energy - 0.75f) * 2f, 0f, 1f) * (1f - MouthFrown);
		Cheek = Math.Clamp((mood - 0.7f) * 2f, 0f, 1f);
	}

	private static float Hash(float v)
	{
		float h = MathF.Sin(v * 127.1f) * 43758.55f;
		return h - MathF.Floor(h);
	}
}
