using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Numerics;
using Moss.Core;

namespace Moss.Windows;

// GDI+ renderer for data-driven part rigs. Consumes a validated RigDef plus
// a solved RigPoseFrame and nothing else, so another backend could replace
// this class without touching the rig model, driver, or layers.
// Immutable geometry is compiled to GraphicsPaths once per RigDef and cached;
// per-frame work is transforms + fills (no JSON, no reflection, no parsing).
public sealed class RigPalette : IDisposable
{
	public Brush Body = Brushes.Transparent;
	public Brush Belly = Brushes.Transparent;
	public Brush Ink = Brushes.Transparent;
	public Brush Accent = Brushes.Transparent;
	public Brush Paper = Brushes.Transparent;
	public Brush Blush = Brushes.Transparent;
	public Brush White = Brushes.Transparent;
	public Brush Coat = Brushes.Transparent;
	public Pen Outline = Pens.Transparent;

	private bool owned;

	public Brush Role(string role)
	{
		return role switch
		{
			"body" => Body,
			"belly" => Belly,
			"ink" => Ink,
			"accent" => Accent,
			"paper" => Paper,
			"blush" => Blush,
			"white" => White,
			_ => Body,
		};
	}

	public static RigPalette FromCharacter(Moss.Core.Character c)
	{
		Color body = ColorTranslator.FromHtml(c.Body);
		Color belly = ColorTranslator.FromHtml(c.Belly);
		Color ink = ColorTranslator.FromHtml(c.Ink);
		Color accent = ColorTranslator.FromHtml(c.Accent);
		Color paper = ColorTranslator.FromHtml(c.Paper);
		static Color Tint(Color a, Color b, float f)
		{
			return Color.FromArgb((int)((float)(int)a.R + (float)(b.R - a.R) * f), (int)((float)(int)a.G + (float)(b.G - a.G) * f), (int)((float)(int)a.B + (float)(b.B - a.B) * f));
		}
		RigPalette pal = new RigPalette
		{
			Body = new SolidBrush(body),
			Belly = new SolidBrush(belly),
			Ink = new SolidBrush(ink),
			Accent = new SolidBrush(accent),
			Paper = new SolidBrush(paper),
			Blush = new SolidBrush(Color.FromArgb(85, 233, 139, 120)),
			White = new SolidBrush(Color.FromArgb(247, 248, 232)),
			Coat = new LinearGradientBrush(
				new RectangleF((0f - c.Width) * 0.6f, (0f - c.Height) * 1.15f, c.Width * 1.2f, c.Height * 1.3f),
				Tint(body, Color.White, 0.24f), Tint(body, ink, 0.08f),
				System.Drawing.Drawing2D.LinearGradientMode.ForwardDiagonal),
			Outline = new Pen(Color.FromArgb(160, ink), 1.45f)
			{
				StartCap = System.Drawing.Drawing2D.LineCap.Round,
				EndCap = System.Drawing.Drawing2D.LineCap.Round,
				LineJoin = System.Drawing.Drawing2D.LineJoin.Round
			},
			owned = true,
		};
		return pal;
	}

	public void Dispose()
	{
		if (!owned)
		{
			return;
		}
		owned = false;
		Body.Dispose();
		Belly.Dispose();
		Ink.Dispose();
		Accent.Dispose();
		Paper.Dispose();
		Blush.Dispose();
		White.Dispose();
		Coat.Dispose();
		Outline.Dispose();
	}
}

public sealed class RigDebugView
{
	public bool Pivots { get; set; }

	public bool Links { get; set; }

	public bool Boxes { get; set; }

	public bool Targets { get; set; }

	public Vector2? Target { get; set; }

	public bool Any => Pivots || Links || Boxes || Targets;
}

public static class RigRenderer
{
	private sealed class CachedPart
	{
		public GraphicsPath[] Paths = Array.Empty<GraphicsPath>();
		public string[] Fills = Array.Empty<string>();
		public string[] Strokes = Array.Empty<string>();
		public float[] Widths = Array.Empty<float>();
		public RectangleF Bounds;
	}

	private sealed class CachedRig
	{
		public CachedPart[] Parts = Array.Empty<CachedPart>();
		public int[] Order = Array.Empty<int>();
	}

	private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RigDef, CachedRig> Cache = new();

	private static readonly object Gate = new();

	public static int CachedCount
	{
		get
		{
			lock (Gate)
			{
				int n = 0;
				foreach (var _ in Cache)
				{
					n++;
				}
				return n;
			}
		}
	}

	private static CachedRig For(RigDef def)
	{
		lock (Gate)
		{
			if (Cache.TryGetValue(def, out CachedRig? cached) && cached != null)
			{
				return cached;
			}
			cached = new CachedRig
			{
				Parts = new CachedPart[def.Parts.Count],
				Order = Enumerable.Range(0, def.Parts.Count).OrderBy(i => def.Parts[i].Z).ThenBy(i => i).ToArray()
			};
			for (int i = 0; i < def.Parts.Count; i++)
			{
				RigPartDef part = def.Parts[i];
				CachedPart cp = new CachedPart
				{
					Paths = new GraphicsPath[part.Geometry.Count],
					Fills = new string[part.Geometry.Count],
					Strokes = new string[part.Geometry.Count],
					Widths = new float[part.Geometry.Count]
				};
				float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
				for (int s = 0; s < part.Geometry.Count; s++)
				{
					RigShape shape = part.Geometry[s];
					GraphicsPath path = new GraphicsPath();
					switch (shape.Kind)
					{
						case "ellipse":
							path.AddEllipse(shape.Pts[0], shape.Pts[1], shape.Pts[2], shape.Pts[3]);
							break;
						case "polygon":
						{
							PointF[] pts = new PointF[shape.Pts.Length / 2];
							for (int k = 0; k < pts.Length; k++)
							{
								pts[k] = new PointF(shape.Pts[k * 2], shape.Pts[k * 2 + 1]);
							}
							path.AddPolygon(pts);
							break;
						}
						case "line":
							path.AddLine(shape.Pts[0], shape.Pts[1], shape.Pts[2], shape.Pts[3]);
							break;
						default: // bezier
							path.AddBezier(shape.Pts[0], shape.Pts[1], shape.Pts[2], shape.Pts[3],
								shape.Pts[4], shape.Pts[5], shape.Pts[6], shape.Pts[7]);
							break;
					}
					cp.Paths[s] = path;
					cp.Fills[s] = shape.Fill;
					cp.Strokes[s] = shape.Stroke;
					cp.Widths[s] = shape.StrokeWidth;
					RectangleF b = path.GetBounds();
					x0 = Math.Min(x0, b.Left); y0 = Math.Min(y0, b.Top);
					x1 = Math.Max(x1, b.Right); y1 = Math.Max(y1, b.Bottom);
				}
				cp.Bounds = RectangleF.FromLTRB(x0, y0, x1, y1);
				cached.Parts[i] = cp;
			}
			Cache.Add(def, cached);
			return cached;
		}
	}

	// Draws in feet-local space (feet at origin, -Y up), mirroring handled by
	// the caller. The driver owns bob/lean/crouch via the root part, so no
	// global Pose transform is applied here.
	public static void DrawRig(Graphics g, RigDef def, RigPoseFrame frame, RigPalette pal, RigDebugView? debug = null)
	{
		CachedRig cached = For(def);
		foreach (int i in cached.Order)
		{
			RigPartDef part = def.Parts[i];
			CachedPart cp = cached.Parts[i];
			GraphicsState state = g.Save();
			try
			{
				g.TranslateTransform(frame.X[i], frame.Y[i]);
				g.RotateTransform(frame.Rot[i]);
				g.ScaleTransform(frame.SX[i], frame.SY[i]);
				g.TranslateTransform(-part.PivotX, -part.PivotY);
				for (int s = 0; s < cp.Paths.Length; s++)
				{
					string kind = part.Geometry[s].Kind;
					if (kind == "line" || kind == "bezier")
					{
						Brush lineBrush = cp.Strokes[s] != "none" ? pal.Role(cp.Strokes[s]) : pal.Role(cp.Fills[s]);
						using Pen pen = new Pen(lineBrush, cp.Widths[s] > 0f ? cp.Widths[s] : 1.5f)
						{
							StartCap = LineCap.Round,
							EndCap = LineCap.Round,
							LineJoin = LineJoin.Round
						};
						g.DrawPath(pen, cp.Paths[s]);
					}
					else
					{
						Brush fill = cp.Fills[s] == "body" ? pal.Coat : pal.Role(cp.Fills[s]);
						g.FillPath(fill, cp.Paths[s]);
						if (cp.Strokes[s] != "none")
						{
							using Pen pen = new Pen(pal.Role(cp.Strokes[s]), cp.Widths[s] > 0f ? cp.Widths[s] : 1.45f)
							{
								StartCap = LineCap.Round,
								EndCap = LineCap.Round,
								LineJoin = LineJoin.Round
							};
							g.DrawPath(pen, cp.Paths[s]);
						}
						else
						{
							g.DrawPath(pal.Outline, cp.Paths[s]);
						}
					}
				}
			}
			finally
			{
				g.Restore(state);
			}
		}
		if (debug != null && debug.Any)
		{
			DrawDebug(g, def, frame, debug);
		}
	}

	private static void DrawDebug(Graphics g, RigDef def, RigPoseFrame frame, RigDebugView debug)
	{
		CachedRig cached = For(def);
		if (debug.Links)
		{
			using Pen pen = new Pen(Color.FromArgb(160, 46, 80, 120), 1f) { DashStyle = DashStyle.Dot };
			for (int i = 0; i < def.Parts.Count; i++)
			{
				string parent = def.Parts[i].ParentId ?? "";
				if (parent.Length == 0)
				{
					continue;
				}
				for (int j = 0; j < def.Parts.Count; j++)
				{
					if (def.Parts[j].Id == parent)
					{
						g.DrawLine(pen, frame.X[j], frame.Y[j], frame.X[i], frame.Y[i]);
						break;
					}
				}
			}
		}
		if (debug.Boxes)
		{
			using Pen pen = new Pen(Color.FromArgb(140, 120, 60, 140), 1f) { DashStyle = DashStyle.Dash };
			for (int i = 0; i < def.Parts.Count; i++)
			{
				RectangleF b = cached.Parts[i].Bounds;
				float rad = frame.Rot[i] * (float)Math.PI / 180f;
				float cos = MathF.Cos(rad), sin = MathF.Sin(rad);
				PointF[] corners = new PointF[4];
				float[] xs = { b.Left, b.Right };
				float[] ys = { b.Top, b.Bottom };
				int k = 0;
				foreach (float yy in ys)
				{
					foreach (float xx in xs)
					{
						float lx = (xx - def.Parts[i].PivotX) * frame.SX[i];
						float ly = (yy - def.Parts[i].PivotY) * frame.SY[i];
						corners[k++] = new PointF(frame.X[i] + lx * cos - ly * sin, frame.Y[i] + lx * sin + ly * cos);
					}
				}
				g.DrawPolygon(pen, corners);
			}
		}
		if (debug.Pivots)
		{
			using Brush brush = new SolidBrush(Color.FromArgb(220, 200, 90, 40));
			for (int i = 0; i < def.Parts.Count; i++)
			{
				g.FillEllipse(brush, frame.X[i] - 2.5f, frame.Y[i] - 2.5f, 5f, 5f);
			}
		}
		if (debug.Targets && debug.Target.HasValue)
		{
			Vector2 t = debug.Target.Value;
			using Pen pen = new Pen(Color.FromArgb(220, 40, 140, 80), 1.5f);
			g.DrawLine(pen, t.X - 7f, t.Y, t.X + 7f, t.Y);
			g.DrawLine(pen, t.X, t.Y - 7f, t.X, t.Y + 7f);
			g.DrawEllipse(pen, t.X - 4f, t.Y - 4f, 8f, 8f);
		}
	}
}
