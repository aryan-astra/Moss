using System.Numerics;
using static System.MathF;

namespace Moss.Windows;

// A short, flexible tail. The first few links pass behind the ball,
// so the visible point of departure can travel freely around its rim.
internal sealed class YarnStrand
{
    private const int Links = 16;
    private const float Length = 4.5f;
    private const float MaxStretch = Length * 1.04f;
    internal const float Reach = Links * Length;
    private readonly Vector2[] points = new Vector2[Links + 1], prior = new Vector2[Links + 1];
    private float lastStep;
    public PointF[] Curve { get; } = new PointF[Links + 1];
    public bool Moving { get; private set; }

    public void Reset(Vector2 anchor, Vector2 extent)
    {
        // Let the loose end trail the toss from the first frame. Against
        // an edge, lay the strand toward open space instead of clipping it.
        int side = anchor.X < extent.X / 2 ? -1 : 1;
        if (Min(anchor.X, extent.X - anchor.X) < Reach + 3) side = -side;
        float spacing = Min(4, ((side < 0 ? anchor.X : extent.X - anchor.X) - 3) / Links);
        int bend = anchor.Y < extent.Y / 2 ? 1 : -1;
        for (int i = 0; i <= Links; i++)
        {
            var p = new Vector2(side * i * spacing, bend * 3.5f * (1 - Cos(i * .54f)));
            points[i] = prior[i] = Vector2.Clamp(anchor + p, new(3), extent - new Vector2(3));
            var local = points[i] - anchor;
            Curve[i] = new(local.X, local.Y);
        }
        Moving = true;
        lastStep = 0;
    }

    public void Step(Vector2 anchor, Vector2 extent, float dt, IReadOnlyList<Rectangle> surfaces,
        Vector2 origin, float dpi, bool reduced)
    {
        // Verlet integration with variable frame spacing. Carry the slack
        // through very long pointer jumps without injecting a huge impulse.
        var travel = anchor - points[0];
        var carry = travel * Max(0, 1 - 14 / Max(1, travel.Length()));
        points[0] = anchor;
        float drag = Exp(-(reduced ? 15 : 4.2f) * dt) * (lastStep > 0 ? dt / lastStep : 1);
        lastStep = dt;
        for (int i = 1; i <= Links; i++)
        {
            var movement = (points[i] - prior[i]) * drag;
            movement *= Min(1, 1400 * dt / Max(.001f, movement.Length()));
            prior[i] = points[i] + carry;
            points[i] = prior[i] + movement + new Vector2(0, 1570 * dt * dt);
        }

        // Adjacent links hold length. A much softer constraint two links
        // apart prevents the thread folding into a pile of sharp corners.
        var limit = extent - new Vector2(3);
        for (int pass = 0; pass < 7; pass++)
        {
            for (int i = Links; i > 1; --i) Relax(i - 2, i, Length * 2, .26f);
            for (int i = 1; i <= Links; i++)
            {
                Relax(i - 1, i, Length, 1);
                points[i] = Vector2.Clamp(points[i], new(3), limit);
            }
        }

        Moving = false;
        for (int i = 1; i <= Links; i++)
        {
            Vector2 d = points[i] - points[i - 1];
            // Leave a little give under tension. Clamping to the exact rest
            // length after each pass adds energy to a hanging thread.
            if (d.LengthSquared() > MaxStretch * MaxStretch)
                points[i] = points[i - 1] + Vector2.Normalize(d) * MaxStretch;
            float floor = limit.Y;
            float x = origin.X + points[i].X * dpi;
            for (int j = 0; j < surfaces.Count; j++)
            {
                var edge = surfaces[j];
                float y = (edge.Top - origin.Y) / dpi - 3;
                if (x < edge.Left || x >= edge.Right || prior[i].Y > y + .01f || y >= floor) continue;
                // A downward drag can pull the preceding link below a window.
                // Release the thread when pinning it here would tear the chain.
                var contact = new Vector2(points[i].X, y);
                if (points[i - 1].Y <= y || Vector2.DistanceSquared(points[i - 1], contact) <= MaxStretch * MaxStretch)
                    floor = Min(floor, y);
            }
            if (points[i].Y >= floor)
            {
                points[i].Y = prior[i].Y = floor;
                prior[i].X += .56f * (points[i].X - prior[i].X);
            }
            Vector2 local = points[i] - anchor;
            Moving |= Abs(local.X - Curve[i].X) + Abs(local.Y - Curve[i].Y) > .012f;
            Curve[i] = new(local.X, local.Y);
        }
    }

    private void Relax(int a, int b, float length, float stiffness)
    {
        var v = points[b] - points[a];
        float amount = (1 - length / Max(.01f, v.Length())) * stiffness;
        if (a == 0) points[b] -= amount * v;
        else
        {
            points[a] += .5f * amount * v;
            points[b] -= .5f * amount * v;
        }
    }
}
