using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Moss.Core;

namespace Moss.Windows;

// The shared drawings supply model-space paths. The only transform left
// here is the pixel scale, including the extra samples for small sprites.
internal sealed partial class VectorCanvas : LiveFrame, IDisposable
{
    readonly GraphicsPath path = new(FillMode.Winding);
    readonly SolidBrush brush = new(Color.Black);
    readonly Pen pen = new(Color.Black)
    {
        StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
    };
    readonly Stack<GraphicsState> clips = new();
    readonly ColorBlend?[] ramps = new ColorBlend?[9];
    Bitmap? large;

    protected override double PathWidth => path.GetBounds().Width;

    public void Paint(Bitmap frame, ReadOnlySpan<double> stream, Preferences options, Pose pose, float inside)
    {
        Bitmap image = frame;
        if (frame.Width <= 264)
        {
            if (large?.Width != frame.Width * 2)
            {
                large?.Dispose();
                large = new(frame.Width * 2, frame.Height * 2, PixelFormat.Format32bppPArgb);
            }
            image = large;
        }
        var scale = image.Width / 220f;
        float shelter = float.IsFinite(inside) ? Math.Clamp(inside, 0, 1) : 0;
        float inset = BeginFrame(options, shelter);
        using (var g = Graphics.FromImage(image))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.ScaleTransform(scale, scale);
            if (inset != 0) g.TranslateTransform(0, inset);
            Replay(g, stream, options, inset);
        }
        Finish(image, options, pose, shelter, inset);
        if (image == frame) return;

        // Pixel centers lie exactly between four samples. Replace the whole
        // destination, including the transparent margin of the previous pose.
        using var resolve = Graphics.FromImage(frame);
        resolve.CompositingMode = CompositingMode.SourceCopy;
        resolve.PixelOffsetMode = PixelOffsetMode.Half;
        resolve.InterpolationMode = InterpolationMode.Bilinear;
        resolve.DrawImage(image, 0, 0, frame.Width, frame.Height);
    }

    static PointF Point(ReadOnlySpan<double> data, ref int i) => new((float)data[i++], (float)data[i++]);

    void Replay(Graphics g, ReadOnlySpan<double> data, Preferences options, float inset)
    {
        clips.Clear();
        path.Reset();
        path.FillMode = FillMode.Winding;
        PointF? current = null;
        PointF start = default;
        int i = 0;
        while (i < data.Length)
        {
            switch ((int)data[i++])
            {
                case 0: return;
                case 1:
                    path.Reset();
                    path.FillMode = FillMode.Winding;
                    current = null;
                    break;
                case 2:
                    path.StartFigure();
                    current = start = Point(data, ref i);
                    break;
                case 3:
                    var end = Point(data, ref i);
                    if (current is { } from) path.AddLine(from, end);
                    else start = end;
                    current = end;
                    break;
                case 4:
                    var a = Point(data, ref i);
                    var b = Point(data, ref i);
                    var c = Point(data, ref i);
                    if (current == null) start = a;
                    path.AddBezier(current ?? a, a, b, c);
                    current = c;
                    break;
                case 5:
                    if (current != null)
                    {
                        path.CloseFigure();
                        current = start;
                    }
                    break;
                case 6:
                    brush.Color = Tint(data[i++], options);
                    g.FillPath(brush, path);
                    break;
                case 7:
                    pen.Color = Tint(data[i++], options);
                    pen.Width = (float)data[i++];
                    if (pen.Width > 0) g.DrawPath(pen, path);
                    break;
                case 8:
                    Anchor((int)data[i++], Point(data, ref i), (float)data[i++], inset);
                    break;
                case 9:
                    clips.Push(g.Save());
                    g.SetClip(path, CombineMode.Intersect);
                    break;
                case 10:
                    g.Restore(clips.Pop());
                    break;
                case 11:
                    var p = Point(data, ref i);
                    var q = Point(data, ref i);
                    int count = (int)data[i++];
                    Gradient(g, p, q, data.Slice(i, count * 2), options);
                    i += count * 2;
                    break;
                default: throw new InvalidDataException($"Unknown drawing command {data[i - 1]}");
            }
        }
    }

    void Gradient(Graphics g, PointF p, PointF q, ReadOnlySpan<double> stops, Preferences options)
    {
        if (stops.IsEmpty || p == q) return;
        // GDI+ requires explicit endpoints, even if the first or last
        // Canvas color stop was set partway along the gradient.
        int left = stops[0] > 0 ? 1 : 0, right = stops[^2] < 1 ? 1 : 0;
        int count = stops.Length / 2 + left + right;
        // InterpolationColors copies the stops into GDI+. Reuse the
        // managed color and position arrays for the next path.
        var blend = count < ramps.Length ? ramps[count] ??= new(count) : new ColorBlend(count);
        blend.Positions[0] = 0;
        blend.Positions[^1] = 1;
        for (int j = 0; j < stops.Length; j += 2)
        {
            blend.Positions[left + j / 2] = (float)stops[j];
            blend.Colors[left + j / 2] = Tint(stops[j + 1], options);
        }
        if (left != 0) blend.Colors[0] = blend.Colors[1];
        if (right != 0) blend.Colors[^1] = blend.Colors[^2];
        using var gradient = new LinearGradientBrush(p, q, blend.Colors[0], blend.Colors[^1])
        {
            WrapMode = WrapMode.TileFlipXY,
            InterpolationColors = blend
        };
        g.FillPath(gradient, path);
    }

    public void Dispose()
    {
        large?.Dispose();
        pen.Dispose();
        brush.Dispose();
        path.Dispose();
    }
}
