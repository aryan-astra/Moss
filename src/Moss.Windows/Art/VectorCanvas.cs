using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Moss.Core;

namespace Moss.Windows;

// The shared drawings supply model-space paths. The only transform left
// here is the pixel scale, including the extra samples for small sprites.
internal sealed partial class VectorCanvas : IDisposable
{
    readonly GraphicsPath path = new(FillMode.Winding);
    readonly SolidBrush brush = new(Color.Black);
    readonly Pen pen = new(Color.Black)
    {
        StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
    };
    readonly Stack<GraphicsState> clips = new();
    readonly (PointF Sole, float Pressure)[] feet = new (PointF, float)[4];
    int footCount;
    Bitmap? large;

    public RectangleF Bounds { get; private set; }
    public RectangleF HeadBounds { get; private set; }
    public PointF Head { get; private set; }
    public PointF Contact { get; private set; }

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
        // Folded feet sit higher than the extended paws of the cats and dogs.
        // Ease them behind the foreground rim as the animal enters its bed.
        float inset = shelter * (options.Pet switch
        {
            Species.Cat or Species.BlackCat or Species.Dog or Species.Fox or Species.Rabbit => 0,
            Species.Bean or Species.Bear or Species.Panda => 5,
            Species.Mouse => 12,
            _ => 8
        });
        Head = Contact = PointF.Empty;
        HeadBounds = RectangleF.Empty;
        footCount = 0;
        using (var g = Graphics.FromImage(image))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.ScaleTransform(scale, scale);
            if (inset != 0) g.TranslateTransform(0, inset);
            Replay(g, stream, options, inset);
        }
        Finish(image, scale, options, pose, shelter, inset);
        FitAnchors(pose);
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
    static Color Argb(double value) => Color.FromArgb(unchecked((int)(long)value));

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
                    brush.Color = Tint(Argb(data[i++]), options);
                    g.FillPath(brush, path);
                    break;
                case 7:
                    pen.Color = Tint(Argb(data[i++]), options);
                    pen.Width = (float)data[i++];
                    if (pen.Width > 0) g.DrawPath(pen, path);
                    break;
                case 8:
                    int kind = (int)data[i++];
                    var anchor = Point(data, ref i);
                    anchor.Y += inset;
                    float r = (float)data[i++];
                    if (anchor.X is not (>= 0 and <= 220) || anchor.Y is not (>= 0 and <= 220)) break;
                    if (kind == 1 && r is > 0 and <= 110)
                    {
                        Head = anchor;
                        HeadBounds = new(Head.X - r, Head.Y - .87f * r, 2 * r, 1.74f * r);
                    }
                    if (kind == 2) Contact = anchor;
                    if (kind == 3 && footCount < feet.Length && float.IsFinite(r))
                        feet[footCount++] = (anchor, Math.Clamp(r, 0, 1));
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
                    Gradient(g, p, q, data.Slice(i, count * 2));
                    i += count * 2;
                    break;
                default: throw new InvalidDataException($"Unknown drawing command {data[i - 1]}");
            }
        }
    }

    // Remap only the shared artists' coat pigments. Leave linework, irises,
    // paws, beaks and accessories in their original colors.
    Color Tint(Color color, Preferences options)
    {
        if (options.Coat == Coat.Natural || options.Pet == Species.Finch) return color;
        var (fur, shade, stripe) = options.Coat switch
        {
            Coat.Midnight => (0x39354f, 0x2a253e, 0x211e33),
            Coat.Ginger   => (0xe98439, 0xcf562b, 0x91362a),
            Coat.Snow     => (0xf5ede5, 0xdccbc1, 0xbfa899),
            Coat.Cocoa    => (0x986047, 0x794431, 0x60342c),
            _             => (0x94afbc, 0x728da3, 0x56687d)
        };
        int rgb = color.ToArgb() & 0xffffff;
        int dye = rgb switch
        {
            // Ducky shares pure white with the small highlights on the glasses.
            0xffffff when options.Guest && options.Pet == Species.Aviator && path.GetBounds().Width > 8 => fur,
            0xffa957 or 0xffab64 or 0x28273d or 0x353358 or 0x050508 or 0x17152e or // cats
            0xdf9b58 or 0xf7b263 or 0xed7937 or 0xff8538 or // canids
            0x73c9df or 0x79dafe or 0x354771 or 0xffe06a or 0xfffdf5 or // birds
            0x9acd51 or 0xa6bd4c or 0xc990ff or 0xbc92df or 0xfff5e9 or // spring
            0xfff8e9 or 0xdb8952 or 0xc5804e or 0xdc937a or 0xc78961 or 0xa25b36 or 0xab653a => fur,
            0xe67b3e or 0xe67554 or 0x1b192e or 0x23203d or 0xbf7541 or 0xde8246 or 0xc95129 or
            0xdc502e or 0x438db9 or 0x519fef or 0x304066 or 0xffcd48 or 0xfff9ef or 0x68a449 or
            0x809639 or 0xb37ce4 or 0xb67bef or 0xa279cc or 0xefd8d0 or 0xded4d7 or 0xb56342 or
            0xa45e40 or 0x975237 or 0x925339 => shade,
            0xb64b29 or 0xcb5137 or 0x82432f or 0x9a503e or 0x54312d or 0x523139 or 0x326798 or
            0x466ac9 or 0x243052 or 0xffb841 or 0xeadfea or 0x9465ba or 0x754330 or 0x85472e => stripe,
            _ => rgb
        };
        return Color.FromArgb(color.A, Color.FromArgb(dye));
    }

    void Gradient(Graphics g, PointF p, PointF q, ReadOnlySpan<double> stops)
    {
        if (stops.IsEmpty || p == q) return;
        // GDI+ requires explicit endpoints, even if the first or last
        // Canvas color stop was set partway along the gradient.
        int left = stops[0] > 0 ? 1 : 0, right = stops[^2] < 1 ? 1 : 0;
        var blend = new ColorBlend(stops.Length / 2 + left + right);
        blend.Colors[0] = Argb(stops[1]);
        blend.Colors[^1] = Argb(stops[^1]);
        blend.Positions[^1] = 1;
        for (int j = 0; j < stops.Length; j += 2)
        {
            blend.Positions[left + j / 2] = (float)stops[j];
            blend.Colors[left + j / 2] = Argb(stops[j + 1]);
        }
        using var gradient = new LinearGradientBrush(p, q, blend.Colors[0], blend.Colors[^1])
        {
            WrapMode = WrapMode.TileFlipXY,
            InterpolationColors = blend
        };
        g.FillPath(gradient, path);
    }

    void FitAnchors(Pose pose)
    {
        if (Bounds.IsEmpty) return;
        float mid = Bounds.Left + Bounds.Width / 2;
        if (HeadBounds.IsEmpty || !Bounds.Contains(Head))
        {
            float r = Math.Min(Bounds.Width * .37f, Bounds.Height * .34f);
            Head = new(mid, Bounds.Top + .41f * Bounds.Height);
            HeadBounds = new(Head.X - r, Head.Y - r, 2 * r, 2 * r);
        }
        else if (!Bounds.Contains(HeadBounds))
        {
            // The scalar anchor can overestimate one axis as the head
            // squashes on landing. Keep the center locked to the artwork.
            float rx = Math.Min(HeadBounds.Width / 2, Math.Min(Head.X - Bounds.Left, Bounds.Right - Head.X));
            float ry = Math.Min(HeadBounds.Height / 2, Math.Min(Head.Y - Bounds.Top, Bounds.Bottom - Head.Y));
            HeadBounds = new(Head.X - rx, Head.Y - ry, 2 * rx, 2 * ry);
        }
        if (!Contact.IsEmpty) return;
        int side = pose.Action switch
        {
            Act.Left => -1,
            Act.Right => 1,
            Act.Build or Act.Kick or Act.Wave => pose.Direction < 0 ? -1 : 1,
            _ => 0
        };
        Contact = new(mid + side * .18f * Bounds.Width, Bounds.Bottom - .08f * Bounds.Height);
    }

    public void Dispose()
    {
        large?.Dispose();
        pen.Dispose();
        brush.Dispose();
        path.Dispose();
    }
}
