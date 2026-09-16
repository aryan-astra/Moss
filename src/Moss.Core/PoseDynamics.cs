using System;
using System.Numerics;

namespace Moss.Core;

public static class PoseDynamics
{
	public static (Vector2 Elbow, Vector2 Hand) Arm(Vector2 shoulder, Vector2 target, float upper, float lower, int bend)
	{
		Vector2 vector = target - shoulder;
		float num = vector.Length();
		Vector2 vector2 = ((num > 0.001f) ? (vector / num) : Vector2.UnitY);
		float num2 = Math.Clamp(num, Math.Abs(upper - lower) + 0.001f, upper + lower - 0.001f);
		float num3 = (upper * upper - lower * lower + num2 * num2) / (2f * num2);
		float num4 = MathF.Sqrt(Math.Max(0f, upper * upper - num3 * num3));
		return (Elbow: shoulder + vector2 * num3 + new Vector2(0f - vector2.Y, vector2.X) * num4 * bend, Hand: shoulder + vector2 * num2);
	}

	public static Vector2 Foot(float cycle, float stride, float lift)
	{
		cycle -= MathF.Floor(cycle);
		if (cycle < 0.6f)
		{
			return new Vector2(stride * (0.5f - cycle / 0.6f), 0f);
		}
		float num = (cycle - 0.6f) / 0.4f;
		return new Vector2(stride * (-0.5f + num), (0f - MathF.Sin(num * (float)Math.PI)) * lift);
	}

	// Weighted, angle-limited 2-bone IK. Weight blends the previous hand
	// position toward the target (0 = hold, 1 = full reach); the shoulder
	// angle is clamped into [minDeg, maxDeg] (Constraints convention:
	// degrees from +Y down, clockwise positive). Reach is clamped by Arm().
	// Extension point: longer chains (spine, multi-segment tails) should use
	// a FABRIK pass built on these same primitives, not a new framework.
	public static (Vector2 Elbow, Vector2 Hand) ArmLimited(Vector2 shoulder, Vector2 currentHand, Vector2 target,
		float upper, float lower, int bend, float weight, float minDeg, float maxDeg)
	{
		float w = Math.Clamp(weight, 0f, 1f);
		Vector2 goal = currentHand + (target - currentHand) * w;
		(Vector2 elbow, Vector2 hand) = Arm(shoulder, goal, upper, lower, bend);
		Vector2 dir = hand - shoulder;
		if (dir.LengthSquared() < 0.000001f)
		{
			return (elbow, hand);
		}
		float angle = MathF.Atan2(dir.X, dir.Y) * 180f / (float)Math.PI;
		float clamped = Constraints.ClampAngleDeg(angle, minDeg, maxDeg);
		if (Math.Abs(clamped - Constraints.WrapDeg(angle)) < 0.001f)
		{
			return (elbow, hand);
		}
		float rad = clamped * (float)Math.PI / 180f;
		float len = dir.Length();
		Vector2 fixedHand = shoulder + new Vector2(MathF.Sin(rad), MathF.Cos(rad)) * len;
		(Vector2 elbow2, Vector2 hand2) = Arm(shoulder, fixedHand, upper, lower, bend);
		return (elbow2, hand2);
	}
}
