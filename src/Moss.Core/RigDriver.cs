using System;
using System.Numerics;

namespace Moss.Core;

// Animation layers for the part rig. Consumes the same inputs as the legacy
// renderer (Motion, Pose, velocity, clocks, interaction, music) and produces
// per-part local offsets, blended in fixed order so the result is fully
// deterministic: Base -> Secondary -> Reaction -> Interaction -> Gaze ->
// Expression. Blend modes: override (base), additive, weighted.
public sealed class RigDriver
{
	private readonly RigDef def;

	private readonly int n;

	private readonly float[] rot;
	private readonly float[] dx;
	private readonly float[] dy;
	private readonly float[] sx;
	private readonly float[] sy;

	private readonly SpringState[] springs;

	private readonly GazeState gaze = new GazeState();

	private readonly ExpressionState expression = new ExpressionState();

	private readonly RigPoseFrame frame;

	private Motion prevMotion;

	private float prevBob;

	private float reactionT = -1f;

	private float reactionAmp;

	private int feetSeen;

	public float SecondaryWeight { get; set; } = 1f;

	public float ReactionWeight { get; set; } = 1f;

	public float InteractionWeight { get; set; } = 1f;

	public float GazeWeight { get; set; } = 1f;

	public float ExpressionWeight { get; set; } = 1f;

	public float SpringStiffnessScale { get; set; } = 1f;

	public RigPoseFrame Frame => frame;

	public GazeState Gaze => gaze;

	public ExpressionState Expression => expression;

	public RigDriver(RigDef rig)
	{
		rig.Validate();
		def = rig;
		n = rig.Parts.Count;
		rot = new float[n];
		dx = new float[n];
		dy = new float[n];
		sx = new float[n];
		sy = new float[n];
		springs = new SpringState[n];
		frame = new RigPoseFrame(rig);
		for (int i = 0; i < n; i++)
		{
			sx[i] = 1f;
			sy[i] = 1f;
		}
	}

	public void Impulse(float amp)
	{
		reactionT = 0f;
		reactionAmp = Math.Clamp(amp, 0f, 2f);
	}

	public void Step(float dt, float time, Creature creature, Animator animator, Pose pose, float speed, float beatPulse, Vector2 gazeTarget)
	{
		if (dt <= 0f)
		{
			return;
		}
		Motion motion = creature.Motion;
		if (motion != prevMotion)
		{
			if (motion == Motion.Impact)
			{
				Impulse(1f);
			}
			else if (motion == Motion.Startled)
			{
				Impulse(0.4f);
			}
			prevMotion = motion;
		}
		Array.Clear(rot, 0, n);
		Array.Clear(dx, 0, n);
		Array.Clear(dy, 0, n);
		for (int i = 0; i < n; i++)
		{
			sx[i] = 1f;
			sy[i] = 1f;
		}

		// ---- Base layer (override): legacy Pose channels mapped onto parts.
		// Gait rides the Animator's distance clock, exactly like the legacy
		// renderer, so rigged feet cannot slide.
		float gait = MathF.Sin(animator.GaitCycle * ((float)Math.PI * 2f) * 2f);
		float stride = Math.Clamp(Math.Abs(speed) / 65f, 0f, 1f);
		feetSeen = 0;
		for (int i = 0; i < n; i++)
		{
			RigPartDef part = def.Parts[i];
			switch (part.Channel)
			{
				case "root":
					dy[i] = -pose.Bob;
					rot[i] = pose.Lean + creature.Balance;
					sx[i] = 1f + pose.Crouch * 0.25f;
					sy[i] = 1f - pose.Crouch;
					if (motion == Motion.Dancing)
					{
						sy[i] += beatPulse * 0.02f;
					}
					break;
				case "ears":
					rot[i] = pose.Ears * 30f;
					break;
				case "arms":
					rot[i] = pose.Arms * 4f + gait * 6f;
					break;
				case "tail":
					rot[i] = gait * 5f;
					break;
				case "feet":
				{
					Vector2 step = PoseDynamics.Foot(animator.GaitCycle + (feetSeen > 0 ? 0.5f : 0f), 23f, 7f);
					feetSeen++;
					dx[i] = step.X * stride * creature.Facing;
					dy[i] = step.Y * stride;
					break;
				}
			}
		}

		// ---- Secondary layer (weighted): springs chase base rotation for
		// lag/follow-through on tail + arms; breathing on the body.
		float sw = Math.Clamp(SecondaryWeight, 0f, 1f);
		if (sw > 0f)
		{
			for (int i = 0; i < n; i++)
			{
				RigSpring? spring = def.Parts[i].Spring;
				if (spring == null)
				{
					continue;
				}
				float k = spring.Stiffness * Math.Max(0.1f, SpringStiffnessScale);
				float c = spring.Damping > 0f ? spring.Damping : Spring.CriticalDamping(k);
				Spring.Step(ref springs[i], rot[i], k, c, dt);
				rot[i] += (springs[i].Value - rot[i]) * sw;
			}
			int body = FindChannel("root");
			if (body >= 0 && IsCalm(motion))
			{
				float breathe = MathF.Sin(time * 1.5f) * 0.012f * sw;
				sx[body] += breathe;
				sy[body] -= breathe;
			}
		}

		// ---- Reaction layer (weighted one-shot): anticipation dip +
		// overshoot settle on the root after impacts/startles.
		float rw = Math.Clamp(ReactionWeight, 0f, 1f);
		if (rw > 0f && reactionT >= 0f)
		{
			reactionT += dt;
			float dur = 0.5f;
			if (reactionT >= dur)
			{
				reactionT = -1f;
			}
			else
			{
				int root = FindChannel("root");
				if (root >= 0)
				{
					float t = reactionT / dur;
					float dip = Curves.EaseInOutCubic(Math.Min(t * 2f, 1f));
					float set = Curves.EaseOutBack(Math.Clamp((t - 0.25f) / 0.75f, 0f, 1f));
					float amp = reactionAmp * rw;
					sy[root] -= 0.12f * amp * dip * (1f - set * 0.5f);
					sx[root] += 0.04f * amp * dip;
					rot[root] += 3f * amp * (dip - set) * 0.5f;
				}
			}
		}

		// ---- Interaction layer (additive): tug lean, held dangle, grip gaze.
		float iw = Math.Clamp(InteractionWeight, 0f, 1f);
		if (iw > 0f)
		{
			int root = FindChannel("root");
			if (root >= 0)
			{
				if (creature.Tug > 0.01f)
				{
					rot[root] += -creature.Facing * creature.Tug * 12f * iw;
				}
				if (creature.Held)
				{
					rot[root] += MathF.Sin(time * 3f) * 2f * iw;
				}
			}
		}

		// ---- Gaze layer (additive, rate-limited pursuit + saccades).
		float gw = Math.Clamp(GazeWeight, 0f, 1f);
		if (gw > 0f)
		{
			Vector2 toTarget = gazeTarget - creature.Position;
			Vector2 desired = new Vector2(
				Math.Clamp(toTarget.X / 100f, -3f, 3f),
				Math.Clamp(toTarget.Y / 140f, -2.5f, 2.5f));
			gaze.Update(dt, time, desired, gw);
			for (int i = 0; i < n; i++)
			{
				if (def.Parts[i].Channel == "gaze")
				{
					rot[i] += (gaze.Current.X * 2f + gaze.Fixation.X) * gw;
					dy[i] += gaze.Current.Y * 0.6f * gw;
				}
				else if (def.Parts[i].Channel == "expression")
				{
					dx[i] += (gaze.Current.X * 0.4f + gaze.Fixation.X * 0.5f) * gw;
				}
			}
		}

		// ---- Expression layer (override eyes, additive beak).
		float ew = Math.Clamp(ExpressionWeight, 0f, 1f);
		if (ew > 0f)
		{
			expression.SetMood(creature.Mood, creature.Energy);
			float eyeTarget = motion == Motion.Sleeping || motion == Motion.Petted ? 0.1f : pose.Eyes;
			expression.Update(dt, time, eyeTarget);
			expression.Pupil = gaze.Current * 0.3f;
			for (int i = 0; i < n; i++)
			{
				if (def.Parts[i].Channel == "expression")
				{
					sy[i] = 1f - (1f - expression.EyeOpen) * ew;
					dx[i] += expression.Pupil.X * 0.3f * ew;
				}
				else if (def.Parts[i].Channel == "mouth")
				{
					rot[i] += expression.MouthOpen * 12f * ew;
				}
			}
		}

		// ---- Feet planting: counter-translate feet against body bob delta.
		float bobDelta = pose.Bob - prevBob;
		prevBob = pose.Bob;
		if (Math.Abs(bobDelta) > 0.0001f)
		{
			for (int i = 0; i < n; i++)
			{
				if (def.Parts[i].Channel == "feet")
				{
					dy[i] += Constraints.CounterBob(bobDelta);
				}
			}
		}

		// ---- Limits: clamp relative rotation of limited parts.
		for (int i = 0; i < n; i++)
		{
			RigLimits? limits = def.Parts[i].Limits;
			if (limits != null)
			{
				rot[i] = Constraints.ClampAngleDeg(def.Parts[i].RotationDeg + rot[i], limits.MinDeg, limits.MaxDeg)
					- def.Parts[i].RotationDeg;
			}
		}

		float rootX = 0f;
		float rootY = 0f;
		RigSolver.Solve(def, frame, rootX, rootY, rot, dx, dy, sx, sy);
	}

	private int FindChannel(string channel)
	{
		for (int i = 0; i < n; i++)
		{
			if (def.Parts[i].Channel == channel)
			{
				return i;
			}
		}
		return -1;
	}

	private static bool IsCalm(Motion motion)
	{
		return motion == Motion.Idle || motion == Motion.Sitting || motion == Motion.Looking || motion == Motion.Petted;
	}
}
