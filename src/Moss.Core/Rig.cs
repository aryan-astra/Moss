using System;
using System.Collections.Generic;
using System.IO;

namespace Moss.Core;

// Data model for the procedural part rig. Plain data only: no logic besides
// validation. Solved by RigSolver, drawn by the Windows RigRenderer, driven
// by the animation layers. A character without a rig (Rig == null) keeps the
// legacy hardcoded DrawSpecies path, so existing pets are unaffected.
public sealed class RigDef
{
	public List<RigPartDef> Parts { get; set; } = new List<RigPartDef>();

	public void Validate()
	{
		if (Parts == null || Parts.Count == 0 || Parts.Count > 32)
		{
			throw new InvalidDataException("Rig must define 1..32 parts.");
		}
		HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
		int roots = 0;
		for (int i = 0; i < Parts.Count; i++)
		{
			RigPartDef part = Parts[i] ?? throw new InvalidDataException("Rig part is null.");
			part.Validate();
			if (!ids.Add(part.Id))
			{
				throw new InvalidDataException("Duplicate rig part id: " + part.Id);
			}
			string parent = part.ParentId ?? "";
			if (parent.Length == 0)
			{
				roots++;
				continue;
			}
			if (parent.Equals(part.Id, StringComparison.Ordinal))
			{
				throw new InvalidDataException("Rig part cannot parent itself: " + part.Id);
			}
		}
		if (roots != 1)
		{
			throw new InvalidDataException("Rig must have exactly one root part.");
		}
		Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.Ordinal);
		for (int i = 0; i < Parts.Count; i++)
		{
			index[Parts[i].Id] = i;
		}
		foreach (RigPartDef part in Parts)
		{
			string parent = part.ParentId ?? "";
			if (parent.Length == 0)
			{
				continue;
			}
			if (!index.TryGetValue(parent, out int pi))
			{
				throw new InvalidDataException("Unknown rig parent: " + parent);
			}
			if (pi >= index[part.Id])
			{
				throw new InvalidDataException("Rig parts must be ordered parents-first: " + part.Id);
			}
			int depth = 0;
			string walk = parent;
			while (walk.Length > 0)
			{
				if (++depth > 32)
				{
					throw new InvalidDataException("Rig part cycle detected at: " + part.Id);
				}
				RigPartDef next = Parts[index[walk]];
				walk = next.ParentId ?? "";
			}
		}
	}
}

public sealed class RigPartDef
{
	public string Id { get; set; } = "";

	public string ParentId { get; set; } = "";

	public float X { get; set; }

	public float Y { get; set; }

	public float RotationDeg { get; set; }

	public float ScaleX { get; set; } = 1f;

	public float ScaleY { get; set; } = 1f;

	public float PivotX { get; set; }

	public float PivotY { get; set; }

	public int Z { get; set; }

	public string Channel { get; set; } = "none";

	public RigLimits? Limits { get; set; }

	public RigSpring? Spring { get; set; }

	public List<RigShape> Geometry { get; set; } = new List<RigShape>();

	public void Validate()
	{
		if (string.IsNullOrEmpty(Id) || Id.Length > 32)
		{
			throw new InvalidDataException("Invalid rig part id.");
		}
		foreach (char ch in Id)
		{
			if (!(char.IsAsciiLetterOrDigit(ch) || ch == '_'))
			{
				throw new InvalidDataException("Invalid rig part id: " + Id);
			}
		}
		if (ParentId != null && ParentId.Length > 32)
		{
			throw new InvalidDataException("Invalid rig parent id.");
		}
		float[] finite = { X, Y, RotationDeg, ScaleX, ScaleY, PivotX, PivotY };
		foreach (float v in finite)
		{
			if (!float.IsFinite(v) || Math.Abs(v) > 1024f)
			{
				throw new InvalidDataException("Rig part out of range: " + Id);
			}
		}
		if (ScaleX < 0.1f || ScaleX > 4f || ScaleY < 0.1f || ScaleY > 4f)
		{
			throw new InvalidDataException("Rig part scale out of range: " + Id);
		}
		if (Z < -10 || Z > 10)
		{
			throw new InvalidDataException("Rig part Z out of range: " + Id);
		}
		bool channelOk = Channel == "none" || Channel == "root" || Channel == "ears" || Channel == "arms"
			|| Channel == "gaze" || Channel == "expression" || Channel == "mouth" || Channel == "tail" || Channel == "feet";
		if (!channelOk)
		{
			throw new InvalidDataException("Unknown rig channel: " + Channel);
		}
		Limits?.Validate(Id);
		Spring?.Validate(Id);
		if (Geometry == null || Geometry.Count == 0 || Geometry.Count > 24)
		{
			throw new InvalidDataException("Rig part needs 1..24 shapes: " + Id);
		}
		foreach (RigShape shape in Geometry)
		{
			(shape ?? throw new InvalidDataException("Null rig shape in: " + Id)).Validate(Id);
		}
	}
}

public sealed class RigLimits
{
	public float MinDeg { get; set; } = -180f;

	public float MaxDeg { get; set; } = 180f;

	public void Validate(string part)
	{
		if (!float.IsFinite(MinDeg) || !float.IsFinite(MaxDeg) || MinDeg >= MaxDeg
			|| MinDeg < -360f || MaxDeg > 360f)
		{
			throw new InvalidDataException("Invalid rig limits in: " + part);
		}
	}
}

public sealed class RigSpring
{
	public float Stiffness { get; set; } = 120f;

	public float Damping { get; set; }

	public bool Underdamped { get; set; }

	public void Validate(string part)
	{
		if (!float.IsFinite(Stiffness) || !float.IsFinite(Damping)
			|| Stiffness < 0f || Stiffness > 2000f || Damping < 0f || Damping > 200f)
		{
			throw new InvalidDataException("Invalid rig spring in: " + part);
		}
	}
}

public sealed class RigShape
{
	public string Kind { get; set; } = "ellipse";

	public float[] Pts { get; set; } = Array.Empty<float>();

	public string Fill { get; set; } = "body";

	public string Stroke { get; set; } = "none";

	public float StrokeWidth { get; set; }

	public void Validate(string part)
	{
		int need = Kind switch
		{
			"ellipse" => 4,
			"line" => 4,
			"bezier" => 8,
			"polygon" => -1,
			_ => 0,
		};
		if (need == 0 || Pts == null)
		{
			throw new InvalidDataException("Unknown rig shape kind in: " + part);
		}
		if (need < 0)
		{
			if (Pts.Length < 6 || Pts.Length > 32 || (Pts.Length & 1) != 0)
			{
				throw new InvalidDataException("Polygon needs 3..16 points in: " + part);
			}
		}
		else if (Pts.Length != need)
		{
			throw new InvalidDataException("Wrong point count for " + Kind + " in: " + part);
		}
		foreach (float v in Pts)
		{
			if (!float.IsFinite(v) || Math.Abs(v) > 1024f)
			{
				throw new InvalidDataException("Rig shape out of range in: " + part);
			}
		}
		if (!RigRoles.IsFill(Fill) || !RigRoles.IsStroke(Stroke))
		{
			throw new InvalidDataException("Unknown rig color role in: " + part);
		}
		if (!float.IsFinite(StrokeWidth) || StrokeWidth < 0f || StrokeWidth > 8f)
		{
			throw new InvalidDataException("Invalid rig stroke width in: " + part);
		}
	}
}

public static class RigRoles
{
	public static bool IsFill(string role)
	{
		return role == "body" || role == "belly" || role == "ink" || role == "accent"
			|| role == "paper" || role == "blush" || role == "white";
	}

	public static bool IsStroke(string role)
	{
		return role == "none" || IsFill(role);
	}
}
