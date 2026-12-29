using System.Numerics;

namespace Moss.Windows;

// The solver's links carry the weight and swing. Use them as control
// points of one Bézier curve so a change of direction is spread over
// several beads, even when the cord briefly goes slack.
internal sealed class BallChain
{
    public const float Pitch = 4.3f;
    const int Samples = 144, Links = PullCord.Links;
    static readonly float[] weights = BezierWeights();
    readonly Vector2[] previous = new Vector2[Links + 1];
    readonly Vector2[] path = new Vector2[Samples + 1];
    Vector2[] pins = new Vector2[32];
    int count;
    Vector2 center;

    public ReadOnlySpan<Vector2> Points => path;
    // A pin joins the centres of each pair of spheres. Include the
    // two short pins into the ferrule and the ceiling slot.
    public ReadOnlySpan<Vector2> Pins => pins.AsSpan(0, count + 2);
    public ReadOnlySpan<Vector2> Beads => pins.AsSpan(1, count);

    // The number of links never changes. Compute the Bernstein basis
    // once so each animation frame needs only a weighted sum per sample.
    static float[] BezierWeights()
    {
        var basis = new float[(Samples - 1) * (Links + 1)];
        int k = 0;
        for (int i = 1; i < Samples; ++i)
        {
            double t = i / (double)Samples;
            double w = Math.Pow(1 - t, Links);
            for (int j = 0; j <= Links; ++j)
            {
                basis[k++] = (float)w;
                w *= (Links - j) * t / ((j + 1) * (1 - t));
            }
        }
        return basis;
    }

    public void Update(PullCord cord)
    {
        // Layout and each cropped layer use exactly the same geometry.
        if (center == cord.Center && cord.Points.SequenceEqual(previous)) return;
        center = cord.Center;
        cord.Points.CopyTo(previous);
        Span<Vector2> controls = stackalloc Vector2[Links + 1];
        previous.CopyTo(controls);
        path[0] = controls[0] = PullCord.Outlet;
        path[^1] = controls[^1] = cord.Neck;
        // Take up slack as the ferrule approaches the slot. Otherwise
        // the remaining beads can double back through the glass.
        float span = Vector2.Distance(path[0], path[^1]);
        float slack = Math.Min(1, span / (9 * Pitch));
        if (slack < 1)
            for (int i = 1; i < Links; ++i)
            {
                var chord = Vector2.Lerp(path[0], path[^1], i / (float)Links);
                controls[i] = Vector2.Lerp(chord, controls[i], slack * slack);
            }
        // Guide the chain out along the two fittings. Taper the influence
        // of each tangent to zero at the midpoint to avoid a last-bead kink.
        float guide = Math.Min(2 * Pitch, span / Links);
        var axis = (center - path[^1]) / PullCord.Socket;
        const int half = Links / 2;
        for (int i = 1; i < half; ++i)
        {
            float w = (half - i) / (half - 1f);
            controls[i] = Vector2.Lerp(controls[i], path[0] + Vector2.UnitY * (i * guide), w * w);
            controls[Links - i] = Vector2.Lerp(controls[Links - i], path[^1] - axis * (i * guide), w * w);
        }
        // When dragged along the top edge, a tilted socket can point out
        // of the display. Keep the bend visible without moving either pin.
        for (int i = 1; i < Links; ++i) controls[i].Y = Math.Max(Pitch / 2, controls[i].Y);

        int k = 0;
        for (int i = 1; i < Samples; ++i)
        {
            var p = Vector2.Zero;
            foreach (var control in controls) p += control * weights[k++];
            path[i] = p;
        }

        // Measure from the socket. As the chain length changes, only
        // the ceiling end should gain or lose beads.
        pins[0] = path[^1];
        count = 0;
        double distance = 0, next = Pitch * .45;
        for (int i = Samples; i > 0; --i)
        {
            Vector2 a = path[i], b = path[i - 1];
            float length = Vector2.Distance(a, b);
            while (next < distance + length)
            {
                if (count + 2 >= pins.Length) Array.Resize(ref pins, pins.Length * 2);
                pins[++count] = Vector2.Lerp(a, b, (float)((next - distance) / length));
                next += Pitch;
            }
            distance += length;
        }
        pins[count + 1] = path[0];
    }
}
