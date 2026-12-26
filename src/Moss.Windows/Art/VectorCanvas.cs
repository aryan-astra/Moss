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
    Pigments? breed;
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
        breed = options.Coat == Coat.Natural ? null : BreedPigments(options.Breed, options.Anime);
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
                    Gradient(g, p, q, data.Slice(i, count * 2), options);
                    i += count * 2;
                    break;
                default: throw new InvalidDataException($"Unknown drawing command {data[i - 1]}");
            }
        }
    }

    // Scope the guest palettes by ID so a pale coat on one animal doesn't
    // recolor the highlights or accessories of another.
    readonly record struct Pigments(int Fur, int Shade, int Stripe, int Light = -1)
    {
        public int Remap(int rgb, int fur, int shade, int stripe, int light)
        {
            if (rgb == Fur) return fur;
            if (rgb == Shade) return shade;
            if (rgb == Stripe) return stripe;
            return rgb == Light ? light : rgb;
        }
    }

    static Pigments? BreedPigments(string? id, bool anime) => id switch
    {
        "tiger" => new(0xff913b, 0xd65b2c, 0x49252a),
        "lion" => new(0xf6b44f, 0xce7530, 0x923b2b, 0xc8532c),
        "persian" => new(0xfff8ec, 0xd6c5df, 0x9984b2),
        "sphynx" => new(0xf8b8b0, 0xcb7b8d, 0x9d617d),
        "bengal" => new(0xedac57, 0xc67335, 0x633326),
        "ragdoll" => new(0xf6e3cc, 0xccb09e, 0x735366),
        "munchkin" => new(0x414361, 0x292743, 0x8284a6),
        "shorthair" => new(0x889ec5, 0x596d95, 0x49547a),
        "bobtail" => new(0xfffbef, 0xe8c6a2, 0xdf713c),
        "fold" => new(0xdec0a0, 0xad826e, 0x825346),
        "spitz" => anime ? new(0xfffdf9, 0xdad6ef, 0xf5e5e2) : new(0xfffaf2, 0xddd8dc, 0xf5e6dc),
        "collie" => anime ? new(0x464565, 0x312c4f, 0x242039) : new(0x404356, 0x2c2e40, 0x242535),
        "terrier" => anime ? new(0xfffdf4, 0xefd3c3, 0xd66a32) : new(0xfffcf1, 0xe9d6c6, 0xaa532a),
        "pug" => anime ? new(0xffd59b, 0xda9467, 0x694252) : new(0xe7bc85, 0xc08b62, 0x594046),
        "dachshund" => anime ? new(0x75403c, 0x55283b, 0x412237) : new(0x603930, 0x43272c, 0x38212b),
        "retriever" => anime ? new(0xffcb5e, 0xef9737, 0xdb712e) : new(0xefb448, 0xd78d30, 0xbf6726),
        "wolf" => anime ? new(0x8e9fc4, 0x566689, 0x353b60) : new(0x78859e, 0x4f5978, 0x38435d),
        "capybara" => new(0xcf9058, 0xa05d3a, 0x81462f, 0xedb980),
        "hamster" => new(0xf7ad69, 0xd57846, 0xa95336, 0xffd295),
        "hermit" => new(0xf66b49, 0xc33832, 0x8d2734, 0xffac67),
        "frog" => new(0x72c779, 0x37947c, 0xd9ef78, 0xbcf787),
        "axolotl" => new(0xffbac6, 0xe57a9d, 0xed507b, 0xfff0df),
        _ => null
    };

    // Remap only the shared artists' coat pigments. Leave linework, irises,
    // paws, beaks and accessories in their original colors.
    Color Tint(Color color, Preferences options)
    {
        if (options.Coat == Coat.Natural || options.Pet == Species.Finch) return color;
        var (fur, shade, stripe, light) = options.Coat switch
        {
            Coat.Midnight => (0x39354f, 0x2a253e, 0x211e33, 0x585378),
            Coat.Ginger   => (0xe98439, 0xcf562b, 0x91362a, 0xffbd70),
            Coat.Snow     => (0xf5ede5, 0xdccbc1, 0xbfa899, 0xfffdf5),
            Coat.Cocoa    => (0x986047, 0x794431, 0x60342c, 0xbf8662),
            _             => (0x94afbc, 0x728da3, 0x56687d, 0xc4d9e2)
        };
        int rgb = color.ToArgb() & 0xffffff;
        int dye = breed?.Remap(rgb, fur, shade, stripe, light) ?? rgb switch
        {
            // Ducky shares pure white with the small highlights on the glasses.
            0xffffff when options.Guest && options.Pet == Species.Aviator && path.GetBounds().Width > 8 => fur,
            0x22202c or 0x302b4a or 0x252334 when options.Pet == Species.BlackCat && options.Guest => shade,
            0x516792 or 0xfff19a or 0xddf87a or 0xd9ec71 => light,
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

    void Gradient(Graphics g, PointF p, PointF q, ReadOnlySpan<double> stops, Preferences options)
    {
        if (stops.IsEmpty || p == q) return;
        // GDI+ requires explicit endpoints, even if the first or last
        // Canvas color stop was set partway along the gradient.
        int left = stops[0] > 0 ? 1 : 0, right = stops[^2] < 1 ? 1 : 0;
        var blend = new ColorBlend(stops.Length / 2 + left + right);
        blend.Positions[^1] = 1;
        for (int j = 0; j < stops.Length; j += 2)
        {
            blend.Positions[left + j / 2] = (float)stops[j];
            blend.Colors[left + j / 2] = Tint(Argb(stops[j + 1]), options);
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
