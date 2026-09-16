using System;

namespace Moss.Core;

// Forward-kinematics solver for RigDef. Parents-first ordering is enforced by
// RigDef.Validate, so one linear pass suffices. Buffers are caller-owned
// (RigPoseFrame) — the solver allocates nothing per frame.
public sealed class RigPoseFrame
{
	public readonly float[] X;
	public readonly float[] Y;
	public readonly float[] Rot;
	public readonly float[] SX;
	public readonly float[] SY;

	public readonly int[] Parent;

	public RigPoseFrame(RigDef def)
	{
		int n = def.Parts.Count;
		X = new float[n];
		Y = new float[n];
		Rot = new float[n];
		SX = new float[n];
		SY = new float[n];
		Parent = new int[n];
		for (int i = 0; i < n; i++)
		{
			string parent = def.Parts[i].ParentId ?? "";
			Parent[i] = -1;
			if (parent.Length > 0)
			{
				for (int j = 0; j < n; j++)
				{
					if (def.Parts[j].Id.Equals(parent, StringComparison.Ordinal))
					{
						Parent[i] = j;
						break;
					}
				}
			}
		}
	}
}

public static class RigSolver
{
	private const float Deg2Rad = (float)Math.PI / 180f;

	// Layer-composed local offsets (degrees/pixels/multipliers) are inputs;
	// world transforms are outputs. Root is placed at (rootX, rootY).
	public static void Solve(RigDef def, RigPoseFrame frame, float rootX, float rootY,
		float[] rot, float[] dx, float[] dy, float[] sx, float[] sy)
	{
		int n = def.Parts.Count;
		for (int i = 0; i < n; i++)
		{
			RigPartDef part = def.Parts[i];
			int p = frame.Parent[i];
			if (p < 0)
			{
				frame.X[i] = rootX + dx[i];
				frame.Y[i] = rootY + dy[i];
				frame.Rot[i] = part.RotationDeg + rot[i];
				frame.SX[i] = part.ScaleX * sx[i];
				frame.SY[i] = part.ScaleY * sy[i];
				continue;
			}
			float pr = frame.Rot[p] * Deg2Rad;
			float cos = MathF.Cos(pr);
			float sin = MathF.Sin(pr);
			float ox = (part.X + dx[i]) * frame.SX[p];
			float oy = (part.Y + dy[i]) * frame.SY[p];
			frame.X[i] = frame.X[p] + ox * cos - oy * sin;
			frame.Y[i] = frame.Y[p] + ox * sin + oy * cos;
			frame.Rot[i] = frame.Rot[p] + part.RotationDeg + rot[i];
			frame.SX[i] = frame.SX[p] * part.ScaleX * sx[i];
			frame.SY[i] = frame.SY[p] * part.ScaleY * sy[i];
		}
	}
}
