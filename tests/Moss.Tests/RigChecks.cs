using System;
using System.Collections.Generic;
using System.IO;
using Moss.Core;

internal static class RigChecks
{
	private static RigDef Chain(params (string id, string parent, float x, float y, float rot)[] parts)
	{
		RigDef def = new RigDef();
		foreach (var (id, parent, x, y, rot) in parts)
		{
			def.Parts.Add(new RigPartDef
			{
				Id = id,
				ParentId = parent,
				X = x,
				Y = y,
				RotationDeg = rot,
				Geometry = new List<RigShape> { new RigShape { Kind = "ellipse", Pts = new float[] { -5f, -5f, 10f, 10f }, Fill = "body" } }
			});
		}
		def.Validate();
		return def;
	}

	private static float[] Zeros(int n)
	{
		return new float[n];
	}

	private static float[] Ones(int n)
	{
		float[] a = new float[n];
		for (int i = 0; i < n; i++)
		{
			a[i] = 1f;
		}
		return a;
	}

	public static void Run()
	{
		RigDef straight = Chain(("root", "", 0f, 0f, 0f), ("mid", "root", 10f, 0f, 0f), ("tip", "mid", 10f, 0f, 0f));
		RigPoseFrame f = new RigPoseFrame(straight);
		RigSolver.Solve(straight, f, 0f, 0f, Zeros(3), Zeros(3), Zeros(3), Ones(3), Ones(3));
		Program.Check(Math.Abs(f.X[2] - 20f) < 0.001f && Math.Abs(f.Y[2]) < 0.001f, "rig FK propagates straight chain");

		RigPoseFrame f2 = new RigPoseFrame(straight);
		RigSolver.Solve(straight, f2, 0f, 0f, new float[] { 90f, 0f, 0f }, Zeros(3), Zeros(3), Ones(3), Ones(3));
		Program.Check(Math.Abs(f2.X[2]) < 0.01f && Math.Abs(f2.Y[2] - 20f) < 0.01f, "rig FK rotates child offsets by parent");

		RigPoseFrame f3 = new RigPoseFrame(straight);
		RigSolver.Solve(straight, f3, 5f, -3f, Zeros(3), Zeros(3), Zeros(3), new float[] { 2f, 2f, 2f }, new float[] { 2f, 2f, 2f });
		Program.Check(Math.Abs(f3.X[1] - 25f) < 0.01f && Math.Abs(f3.Rot[2]) < 0.001f, "rig FK scales offsets and places root");

		RigPoseFrame fa = new RigPoseFrame(straight);
		RigPoseFrame fb = new RigPoseFrame(straight);
		RigSolver.Solve(straight, fa, 1f, 2f, new float[] { 10f, -5f, 3f }, Zeros(3), Zeros(3), Ones(3), Ones(3));
		RigSolver.Solve(straight, fb, 1f, 2f, new float[] { 10f, -5f, 3f }, Zeros(3), Zeros(3), Ones(3), Ones(3));
		bool same = true;
		for (int i = 0; i < 3; i++)
		{
			same &= fa.X[i] == fb.X[i] && fa.Y[i] == fb.Y[i] && fa.Rot[i] == fb.Rot[i];
		}
		Program.Check(same, "rig solve is deterministic");

		Program.Expect<InvalidDataException>(() =>
		{
			RigDef cyclic = Chain(("a", "b", 0f, 0f, 0f), ("b", "a", 5f, 0f, 0f));
			RigSolver.Solve(cyclic, new RigPoseFrame(cyclic), 0f, 0f, Zeros(2), Zeros(2), Zeros(2), Ones(2), Ones(2));
		}, "rig cycle rejected");
		Program.Expect<InvalidDataException>(() => Chain(("a", "ghost", 0f, 0f, 0f)), "rig missing parent rejected");
		Program.Expect<InvalidDataException>(() => Chain(("kid", "mom", 0f, 0f, 0f), ("mom", "", 0f, 0f, 0f)), "rig child-before-parent rejected");
		Program.Expect<InvalidDataException>(() => Chain(("a", "", 0f, 0f, 0f), ("a", "", 1f, 0f, 0f)), "rig duplicate id rejected");

		RigDef badChannel = Chain(("root", "", 0f, 0f, 0f));
		badChannel.Parts[0].Channel = "tentacle";
		Program.Expect<InvalidDataException>(() => badChannel.Validate(), "rig unknown channel rejected");

		RigDef badShape = Chain(("root", "", 0f, 0f, 0f));
		badShape.Parts[0].Geometry[0].Kind = "torus";
		Program.Expect<InvalidDataException>(() => badShape.Validate(), "rig unknown shape kind rejected");

		SpringState s = new SpringState();
		for (int i = 0; i < 240; i++)
		{
			Spring.Step(ref s, 1f, 120f, Spring.CriticalDamping(120f), 1f / 120f);
		}
		Program.Check(Math.Abs(s.Value - 1f) < 0.01f, "critical spring converges");

		SpringState u = new SpringState();
		int crossings = 0;
		float prev = 0f;
		for (int i = 0; i < 240; i++)
		{
			Spring.Step(ref u, 1f, 60f, 0f, 1f / 120f);
			if ((prev < 1f && u.Value >= 1f) || (prev > 1f && u.Value <= 1f))
			{
				crossings++;
			}
			prev = u.Value;
		}
		Program.Check(crossings >= 2, "undamped spring oscillates");

		SpringState h = new SpringState();
		bool bounded = true;
		for (int i = 0; i < 600; i++)
		{
			Spring.Step(ref h, 1f, 2000f, 50f, 1f / 120f);
			if (!float.IsFinite(h.Value) || Math.Abs(h.Value) > 3f)
			{
				bounded = false;
			}
		}
		Program.Check(bounded, "stiff spring stays bounded");

		var reach = PoseDynamics.ArmLimited(new System.Numerics.Vector2(0f, 0f), new System.Numerics.Vector2(0f, 0f),
			new System.Numerics.Vector2(10f, 0f), 10f, 10f, 1, 1f, -180f, 180f);
		Program.Check((reach.Hand - new System.Numerics.Vector2(10f, 0f)).Length() < 0.05f, "limited IK reaches target");

		var far = PoseDynamics.ArmLimited(new System.Numerics.Vector2(0f, 0f), new System.Numerics.Vector2(0f, 0f),
			new System.Numerics.Vector2(100f, 0f), 10f, 10f, 1, 1f, -180f, 180f);
		Program.Check(Math.Abs((far.Hand - new System.Numerics.Vector2(0f, 0f)).Length() - 20f) < 0.05f, "limited IK clamps reach");

		var bendUp = PoseDynamics.ArmLimited(new System.Numerics.Vector2(0f, 0f), new System.Numerics.Vector2(0f, 0f),
			new System.Numerics.Vector2(10f, 0f), 10f, 10f, 1, 1f, -180f, 180f);
		var bendDown = PoseDynamics.ArmLimited(new System.Numerics.Vector2(0f, 0f), new System.Numerics.Vector2(0f, 0f),
			new System.Numerics.Vector2(10f, 0f), 10f, 10f, -1, 1f, -180f, 180f);
		Program.Check(bendUp.Elbow.Y * bendDown.Elbow.Y < 0f, "limited IK bend flips elbow side");

		Program.Check(Math.Abs(Constraints.ClampAngleDeg(270f, -90f, 90f) - -90f) < 0.001f, "angle clamp wraps");
		Program.Check(Math.Abs(Constraints.LookAtStep(0f, 100f, 10f) - 10f) < 0.001f, "look-at respects rate limit");
		System.Numerics.Vector2 cl = Constraints.ClampLength(new System.Numerics.Vector2(3f, 4f), 2f, 4f);
		Program.Check(Math.Abs(cl.Length() - 4f) < 0.001f, "length clamp limits reach");

		Program.Check(Math.Abs(Curves.SmoothStep(0.5f) - 0.5f) < 0.0001f, "smoothstep midpoint");
		Program.Check(Math.Abs(Curves.EaseInOutCubic(0f)) < 0.0001f && Math.Abs(Curves.EaseInOutCubic(1f) - 1f) < 0.0001f, "cubic endpoints");
		Program.Check(Math.Abs(Curves.EaseOutCubic(1f) - 1f) < 0.0001f, "ease-out endpoint");
		Program.Check(Math.Abs(Curves.CubicBezier(0.25f, 0.1f, 0.25f, 1f, 0f)) < 0.0001f && Math.Abs(Curves.CubicBezier(0.25f, 0.1f, 0.25f, 1f, 1f) - 1f) < 0.0001f, "bezier endpoints");

		GazeState gaze = new GazeState();
		for (int i = 0; i < 240; i++)
		{
			gaze.Update(1f / 120f, i / 120f, new System.Numerics.Vector2(3f, 0f), 1f);
		}
		Program.Check(Math.Abs(gaze.Current.X - 3f) < 0.2f && Math.Abs(gaze.Current.X) <= 3f, "gaze pursues and clamps");

		ExpressionState expr = new ExpressionState();
		float minOpen = 1f;
		for (int i = 0; i < 960; i++)
		{
			expr.Update(1f / 120f, i / 120f, 1f);
			minOpen = Math.Min(minOpen, expr.EyeOpen);
		}
		Program.Check(minOpen < 0.5f, "expression blinks on schedule");

		RigDef offset = Chain(("root", "", 0f, 0f, 0f), ("kid", "root", 3f, 4f, 0f));
		RigPoseFrame fo = new RigPoseFrame(offset);
		RigSolver.Solve(offset, fo, 5f, 5f, Zeros(2), Zeros(2), Zeros(2), Ones(2), Ones(2));
		Program.Check(Math.Abs(fo.X[1] - 8f) < 0.001f && Math.Abs(fo.Y[1] - 9f) < 0.001f, "rig parent translation propagates to child");

		RigDef pivoted = Chain(("root", "", 0f, 0f, 0f), ("mid", "root", 10f, 0f, 0f), ("tip", "mid", 10f, 0f, 0f));
		pivoted.Parts[1].PivotX = 7.5f;
		pivoted.Parts[1].PivotY = -3.25f;
		pivoted.Validate();
		RigPoseFrame fp0 = new RigPoseFrame(straight);
		RigPoseFrame fp1 = new RigPoseFrame(pivoted);
		float[] drot = new float[] { 15f, -8f, 4f };
		RigSolver.Solve(straight, fp0, 2f, -1f, drot, Zeros(3), Zeros(3), Ones(3), Ones(3));
		RigSolver.Solve(pivoted, fp1, 2f, -1f, drot, Zeros(3), Zeros(3), Ones(3), Ones(3));
		bool pivotSame = true;
		for (int i = 0; i < 3; i++)
		{
			pivotSame &= Math.Abs(fp0.X[i] - fp1.X[i]) < 0.0001f && Math.Abs(fp0.Y[i] - fp1.Y[i]) < 0.0001f;
		}
		Program.Check(pivotSame, "rig pivots are render-space only (solver stable)");

		var hold = PoseDynamics.ArmLimited(new System.Numerics.Vector2(0f, 0f), new System.Numerics.Vector2(4f, 0f),
			new System.Numerics.Vector2(10f, 0f), 10f, 10f, 1, 0f, -180f, 180f);
		Program.Check((hold.Hand - new System.Numerics.Vector2(4f, 0f)).Length() < 0.05f, "IK weight zero holds current hand");
		var full = PoseDynamics.ArmLimited(new System.Numerics.Vector2(0f, 0f), new System.Numerics.Vector2(4f, 0f),
			new System.Numerics.Vector2(10f, 0f), 10f, 10f, 1, 1f, -180f, 180f);
		Program.Check((full.Hand - new System.Numerics.Vector2(10f, 0f)).Length() < 0.05f, "IK weight one reaches target");

		Program.Check(Math.Abs(Constraints.CounterBob(2.5f) + 2.5f) < 0.0001f, "counter-bob negates body delta");
		Program.Check(Math.Abs(Curves.Linear(-1f)) < 0.0001f && Math.Abs(Curves.Linear(0.5f) - 0.5f) < 0.0001f && Math.Abs(Curves.Linear(2f) - 1f) < 0.0001f, "linear clamps");
		Program.Check(Math.Abs(Curves.EaseOutBack(0f)) < 0.0001f && Math.Abs(Curves.EaseOutBack(1f) - 1f) < 0.0001f, "ease-out-back endpoints");
		Program.Check(Curves.EaseOutBack(0.7f) > 1f, "ease-out-back overshoots");

		Character legacy = Character.Load(Path.Combine(Program.RepoRoot, "characters", "lark", "character.json"));
		Program.Check(legacy.PartRig == null, "legacy lark has no part rig");
		Character rigged = Character.Load(Path.Combine(Program.RepoRoot, "characters", "larkrigged", "character.json"));
		Program.Check(rigged.PartRig != null && rigged.PartRig.Parts.Count == 9, "rigged lark loads with 9-part rig");
		rigged.PartRig!.Validate();
		Program.Check(true, "rigged lark rig validates");

		RigDef rig = rigged.PartRig;
		int bodyIdx = -1;
		for (int i = 0; i < rig.Parts.Count; i++)
		{
			if (rig.Parts[i].Channel == "root")
			{
				bodyIdx = i;
			}
		}
		Creature ca = new Creature();
		Creature cb = new Creature();
		Animator aa = new Animator(rigged);
		Animator ab = new Animator(rigged);
		aa.Set(Motion.Idle);
		ab.Set(Motion.Idle);
		RigDriver da = new RigDriver(rig);
		RigDriver db = new RigDriver(rig);
		da.SecondaryWeight = 0f;
		db.SecondaryWeight = 1f;
		da.GazeWeight = 0f;
		db.GazeWeight = 0f;
		da.ExpressionWeight = 0f;
		db.ExpressionWeight = 0f;
		da.ReactionWeight = 0f;
		db.ReactionWeight = 0f;
		da.InteractionWeight = 0f;
		db.InteractionWeight = 0f;
		Pose calm = new Pose(0.6f, 0f, 0f, 1f, 0f, 0f);
		float maxA = 0f, maxB = 0f;
		for (int i = 0; i < 120; i++)
		{
			float t = 1f + i / 120f;
			da.Step(1f / 120f, t, ca, aa, calm, 0f, 0f, ca.Position);
			db.Step(1f / 120f, t, cb, ab, calm, 0f, 0f, cb.Position);
			maxA = Math.Max(maxA, Math.Abs(da.Frame.SX[bodyIdx] - 1f));
			maxB = Math.Max(maxB, Math.Abs(db.Frame.SX[bodyIdx] - 1f));
		}
		Program.Check(maxA < 0.002f, "secondary weight zero disables breathing");
		Program.Check(maxB > 0.004f, "secondary weight one enables breathing");
		RigDriver dc = new RigDriver(rig);
		RigDriver dd = new RigDriver(rig);
		for (int i = 0; i < 60; i++)
		{
			dc.Step(1f / 120f, 2f + i / 120f, ca, aa, calm, 0f, 0f, ca.Position);
			dd.Step(1f / 120f, 2f + i / 120f, ca, aa, calm, 0f, 0f, ca.Position);
		}
		bool driverSame = true;
		for (int i = 0; i < rig.Parts.Count; i++)
		{
			driverSame &= dc.Frame.X[i] == dd.Frame.X[i] && dc.Frame.Rot[i] == dd.Frame.Rot[i];
		}
		Program.Check(driverSame, "rig driver is deterministic");
	}
}
