using System.Drawing;
using System.Numerics;
using static System.MathF;

namespace Moss.Core;

// The ends of an exposed top are not necessarily sides of the window.
// A depth of zero means a cut made by another window or the work area.
internal readonly record struct WindowSurface(Rectangle Bounds, int LeftDepth, int RightDepth)
{
    internal const float Half = 63, Feet = 6, Height = 121;

    public static WindowSurface[] Wrap(IReadOnlyList<Rectangle>? windows) =>
        windows?.Select(r => new WindowSurface(r, r.Height, r.Height)).ToArray() ?? [];

    public bool Supports(Vector2 point, float scale) =>
        Abs(point.Y + Feet * scale - Bounds.Top) < .5f &&
        point.X >= Bounds.Left + Half * scale - .01f && point.X <= Bounds.Right - Half * scale + .01f;

    public static Vector2 Below(Vector2 point, Rectangle work, float scale, IReadOnlyList<WindowSurface> windows)
    {
        var floor = Excursion.Floor(work, scale, 0);
        var best = new Vector2(Math.Clamp(point.X, floor.X, Excursion.Floor(work, scale, 1).X), floor.Y);
        foreach (var window in windows)
        {
            var span = window.Bounds;
            float y = span.Top - Feet * scale;
            if (y < point.Y - .01f || y >= best.Y || span.Width < 2 * Half * scale) continue;
            float x = Math.Clamp(point.X, span.Left + Half * scale, span.Right - Half * scale);
            // A slipping animal can reach slightly sideways, never across the screen.
            if (Abs(point.X - x) <= Min(32 * scale, .4f * Max(0, y - point.Y))) best = new(x, y);
        }
        return best;
    }
}

// Solve reachability once at departure, in pet units. Each predecessor
// supplies an actual landing span or wall hold, including disconnected tops.
internal sealed record WindowRoute(Vector2 Base, bool Down, List<WindowRoute.Step> Steps)
{
    internal readonly record struct Step(Vector2 Launch, Vector2 Foot, Vector2 Grip, Vector2 Lip, int Side);
    readonly record struct Platform(float Left, float Right, float Y, float LeftBottom, float RightBottom)
    {
        public float Clamp(float x) => Math.Clamp(x, Left, Right);
    }

    public static WindowRoute? Plan(Vector2 start, Vector2 end, Rectangle work, float scale,
        Personality traits, IReadOnlyList<WindowSurface> surfaces)
    {
        if (surfaces.Count == 0) return null;
        var offset = new Vector2(work.Left, work.Top);
        Vector2 Local(Vector2 v) => (v - offset) / scale;
        float width = work.Width / scale;
        var floor = Local(Excursion.Floor(work, scale, 0));
        var platforms = new List<Platform>();
        Platform? source = null, target = null;
        foreach (var surface in surfaces)
        {
            var r = surface.Bounds;
            float left = (r.Left - work.Left) / scale + WindowSurface.Half;
            float right = (r.Right - work.Left) / scale - WindowSurface.Half;
            float top = (r.Top - work.Top) / scale;
            if (right < left || top < WindowSurface.Height + WindowSurface.Feet) continue;
            var p = new Platform(left, right, top - WindowSurface.Feet,
                top + surface.LeftDepth / scale, top + surface.RightDepth / scale);
            platforms.Add(p);
            if (surface.Supports(start, scale)) source = p;
            if (surface.Supports(end, scale)) target = p;
        }
        bool down = source != null && start.Y < end.Y && (target != null || Abs(Local(end).Y - floor.Y) < 1);
        if (down) (start, end, source, target) = (end, start, target, source);
        if (target is not Platform goal) return null;
        var low = Local(start);
        if (source == goal) return new(low, down, []);
        platforms.RemoveAll(p => p.Y <= goal.Y || p == source);
        platforms.Sort(static (p, q) => q.Y.CompareTo(p.Y));
        platforms.Add(goal);

        bool onFloor = Abs(low.Y - floor.Y) < 1;
        var ground = new Platform(floor.X, Max(floor.X, width - floor.X), floor.Y, 0, 0);
        // A pointer in open space is a launch point, not an invisible walkway.
        var origin = source ?? (onFloor ? ground : new Platform(low.X, low.X, low.Y, 0, 0));
        var route = Search(low, origin);
        if (route != null || down || onFloor) return route;
        // Nothing in reach. Regain the floor before approaching from below.
        return Search(new(ground.Clamp(low.X), floor.Y), ground);

        WindowRoute? Search(Vector2 first, Platform support)
        {
            float contact = traits.Travel == TravelMode.Grip ? 33 : 42;
            float reach = Math.Clamp(1.8f * traits.Leap, 110, 205);
            var nodes = new List<(Platform Span, Vector2 Point, int Prior, Step Step, float Cost)>
                { (support, first, -1, default, 0) };
            foreach (var span in platforms)
            {
                if (span != goal && span.Y >= first.Y) continue;
                float cost = float.PositiveInfinity;
                int prior = -1;
                Step best = default;
                for (int i = 0; i < nodes.Count; ++i)
                {
                    var node = nodes[i];
                    float rise = node.Point.Y - span.Y;
                    if (rise < 0 && (i != 0 || span != goal)) continue;
                    float land = span.Clamp(node.Point.X);
                    if (rise <= traits.Leap && Abs(node.Span.Clamp(land) - land) <= reach)
                    {
                        Offer(new(land, span.Y), new(land, span.Y), new(land, span.Y), 0);
                        continue;
                    }
                    // Ground travelers can jump onto a reachable top, but
                    // they have no foothold on a vertical window side.
                    if (traits.Travel is TravelMode.Ground or TravelMode.Fly) continue;
                    Side(span.Left, span.LeftBottom, 1);
                    Side(span.Right, span.RightBottom, -1);

                    void Side(float lip, float bottom, int side)
                    {
                        float x = lip - side * (WindowSurface.Half + contact);
                        if (bottom <= span.Y + WindowSurface.Feet || x < contact || x > width - contact) return;
                        float foot = Min(node.Point.Y, bottom);
                        if (node.Point.Y - foot > traits.Leap || foot <= span.Y + WindowSurface.Feet) return;
                        float grip = Min(foot, span.Y + traits.Leap * .55f);
                        Offer(new(x, foot), new(x, grip), new(lip, span.Y), side);
                    }

                    void Offer(Vector2 foot, Vector2 grip, Vector2 lip, int side)
                    {
                        var launch = new Vector2(node.Span.Clamp(foot.X), node.Point.Y);
                        if (Abs(launch.X - foot.X) > reach) return;
                        float value = node.Cost + Abs(launch.X - node.Point.X) +
                            Vector2.Distance(launch, foot) + (foot.Y - grip.Y) + Vector2.Distance(grip, lip) + 58;
                        if (value >= cost) return;
                        (cost, prior, best) = (value, i, new(launch, foot, grip, lip, side));
                    }
                }
                if (prior < 0) continue;
                nodes.Add((span, best.Lip, prior, best, cost));
                if (span != goal) continue;
                List<Step> steps = [];
                for (int j = nodes.Count - 1; j > 0; j = nodes[j].Prior) steps.Add(nodes[j].Step);
                if (!down) steps.Reverse();
                return new(first, down, steps);
            }
            return null;
        }
    }
}
