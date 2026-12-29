using System.Drawing;
using System.Globalization;

namespace Moss.Core;

// The desktop.js input layout and stable gallery identifiers are identical
// for the native JavaScript engines on Windows and Linux.
public sealed class LiveArtists
{
    public const int Capacity = 65536;
    readonly int[] artists = new int[Roster.Companions.Count];

    public LiveArtists(string names)
    {
        var ids = names.Split(',');
        for (int i = 0; i < artists.Length; i++)
        {
            string id = Roster.Companions[i].Id;
            artists[i] = Array.IndexOf(ids, id);
            if (artists[i] < 0) throw new InvalidOperationException($"Missing live artwork for {id}");
        }
    }

    // RGB 0 is a valid choice. A negative number preserves the pet's palette.
    static int Pigment(string? color) => color is { Length: 7 } && color[0] == '#' &&
        int.TryParse(color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb)
        ? rgb : -1;

    public void WritePose(Span<double> args, Preferences options, Pose pose, bool singleOutline = false)
    {
        args[0] = artists[Roster.ArtIndex(options)];
        args[1] = options.Anime ? 1 : 0;
        args[2] = (int)pose.Action;
        args[3] = pose.Time;
        args[4] = pose.Progress;
        args[5] = pose.Heading;
        args[6] = pose.Phase;
        args[7] = pose.Speed;
        args[8] = pose.Turn;
        args[9] = pose.Gaze;
        args[10] = pose.Blink;
        args[11] = pose.Twitch;
        args[12] = pose.Direction;
        args[13] = pose.ReducedMotion ? 1 : 0;
        args[14] = pose.Lift;
        args[15] = (int)pose.Travel;
        args[16] = pose.Listening ? pose.Beat : 0;
        args[17] = pose.AimX;
        args[18] = pose.AimY;
        args[19] = pose.StrideDistance;
        args[20] = pose.Push;
        args[21] = pose.TravelWeight;
        args[22] = pose.Seated;
        args[23] = pose.Resting;
        args[24] = pose.Floor.HasValue ? 1 : 0;
        args[25] = pose.Floor.GetValueOrDefault().X;
        args[26] = pose.Floor.GetValueOrDefault().Y;
        args[27] = Pigment(options.CoatColor);
        args[28] = Pigment(options.EyeColor);
        args[29] = Pigment(options.EarColor);
        args[30] = options.EyeSize;
        args[31] = options.EarSize;
        args[32] = args[27] >= 0 || args[28] >= 0 || args[29] >= 0 ||
            args[30] != 1 || args[31] != 1 ? 1 : 0;
        args[33] = (int)options.Outfit;
        args[34] = options.Mittens ? 1 : 0;
        args[35] = (int)options.Thread;
        args[36] = pose.SupportPaw;
        args[37] = singleOutline ? 1 : 0;
        args[38] = pose.Doze;
        args[39] = pose.Overhead;
        if (args.Length > 40) args[40] = pose.Speech;
    }
}

// Both cameras provide a painted silhouette and projected sole positions.
// Keep the floor independent of the camera's rotation and the sticker rim.
internal struct GroundShadow
{
    // A warm sticker edge can glow against dark wallpaper. Keep the
    // deeper floor ink nearly black, independent of that edge.
    public const int FloorRed = 3, FloorGreen = 5, FloorBlue = 9;
    float dx, dy, load, rise, lift, travel;

    public void SetMotion(in Pose pose, bool reducedMotion = false)
    {
        // Release the feet at takeoff. The window follows the jump, while
        // the fading shadow stays on the landing surface.
        bool still = pose.ReducedMotion || reducedMotion;
        lift = still ? 0 : Math.Clamp(pose.Lift, 0, 1);
        rise = (pose.Action == Act.Jump ? Choreography.JumpHeight : 28) * lift;
        // During a stride the root travels continuously but the supporting
        // paw switches sides. Ease onto the root to avoid a sideways jump.
        travel = still ? 0 : pose.TravelWeight >= 0
            ? Math.Clamp(pose.TravelWeight, 0, 1) : Choreography.Ease(pose.Speed / 70);
    }

    public void Plant(PointF sole, float pressure)
    {
        dx += (sole.X - 110) * pressure;
        dy += (sole.Y - 145) * pressure;
        load += pressure;
    }

    public readonly Footprint Project<T>(ReadOnlySpan<T> pixels, T empty, int size,
        Rectangle body, float shelter, float inset = 0, bool deepShadow = false, bool feline = false,
        bool outlined = false) where T : IEquatable<T>
    {
        float scale = size / 220f;
        // Sample the unoutlined drawing on a fixed grid. Project the upper
        // surfaces farther right under the same light as the sculpted coats.
        // Its first two moments capture a lean or a long grip without giving
        // every disconnected toe, ear and tail a separate hard shadow.
        int step = Math.Max(1, (int)MathF.Round(2 * scale));
        int count = 0;
        float lateral = 0, sum = 0, squares = 0;
        int left = body.Left / step * step;
        for (int y = body.Top / step * step; y < body.Bottom; y += step)
        {
            float offset = .29f * (body.Bottom - y - .5f) / scale;
            for (int x = left; x < body.Right; x += step)
            {
                if (pixels[y * size + x].Equals(empty)) continue;
                float center = (x + .5f) / scale - 110;
                lateral += center;
                float u = center + offset;
                sum += u;
                squares += u * u;
                count++;
            }
        }
        count = Math.Max(1, count);
        float mean = sum / count;
        float spread = MathF.Sqrt(Math.Max(0, squares / count - mean * mean));
        float floor = 147 + inset;
        float edge = body.Bottom / scale - floor;
        // A roll or bounding stride can lift the whole drawing even when
        // the window itself stays on the floor.
        float air = Math.Max(lift, Math.Clamp((-edge - 4) / Choreography.JumpHeight, 0, 1));
        float radius = Math.Clamp(17 + 2.1f * spread, 34, 74) + 9 * air;

        // The front of a thick sculpted paw can lie several units beyond
        // its sole. Keep the contact under the visible edge at rest, then
        // release it onto a fixed floor during strides and takeoff.
        float grounded = 1 - Choreography.Ease(2 * air);
        float blend = grounded * (1 - travel) / (1 + load);
        float lean = .4f * body.Width / scale;
        float cx = 110 + (dx + Math.Clamp(lateral / count, -lean, lean)) * blend;
        cx = Math.Clamp(cx, radius + 2, 218 - radius);
        float sole = Math.Clamp((dy - inset * load) * blend, -4, 4);
        float rest = .9f * Math.Clamp(edge, -3, 16);
        // When a moving grip reaches toward the viewer, extend the fade
        // toward the near paw without dragging the far edge off the floor.
        float front = grounded * travel * Math.Clamp(edge - 6, 0, 12);
        float depth = 9 + .08f * radius + 5 * air + .4f * front;
        float cy = floor + rise + .1f * sole + grounded * (rest * (1 - travel) + 3 * travel) + .4f * front;
        float cast = cx + Math.Clamp(110 + mean - cx, -.4f * radius, .4f * radius);
        cast = Math.Clamp(cast, radius + 2, 218 - radius);
        // Extend the soft cast beyond the sticker, keeping its tighter
        // contact under the feet. Release the extra density at takeoff
        // and as the bedding takes over. Cats need a denser penumbra
        // outside the pale rim to stay grounded on charcoal desktops.
        float extra = deepShadow ? grounded * (1 - shelter) : 0;
        // The white border hides the darkest part at desktop scale.
        // Follow the visible edge while leaving bare paws and jumps alone.
        if (feline && outlined) cy += 2.1f * extra;
        depth += (feline ? 2.8f : 1.5f) * extra;
        float contact = (.095f + .18f * shelter) * grounded + (feline ? .14f : .075f) * extra;
        float diffuse = (.155f + (feline ? .19f : .085f) * extra) / (1 + 4 * air);
        return new(cx * scale, cy * scale, cast * scale, radius * scale, depth * scale,
            contact, diffuse);
    }

    internal readonly record struct Footprint(float X, float Y, float Cast, float Radius,
        float Depth, float Contact, float Diffuse)
    {
        public Rectangle Area => Rectangle.FromLTRB((int)(Math.Min(X, Cast) - Radius), (int)(Y - Depth),
            (int)(Math.Max(X, Cast) + Radius) + 1, (int)(Y + Depth) + 1);

        public float Opacity(float x, float y)
        {
            float v = (y - Y) / Depth;
            if (MathF.Abs(v) >= 1) return 0;
            float u = (x - Cast) / Radius;
            float soft = float.MaxNative(0, 1 - u * u - v * v);
            float p = (x - X) / Radius;
            float close = float.MaxNative(0, 1 - 1.8f * p * p - 2.8f * v * v);
            return Diffuse * soft * soft + Contact * close * close;
        }
    }
}

// Both rasterizers paint into square, tightly packed premultiplied ARGB
// images. Geometry exposed to the follower stays in 220-unit model space.
public abstract class LiveFrame
{
    GroundShadow ground;
    Pigments? breed;
    float[] distance = [];

    public RectangleF Bounds { get; private set; }
    public RectangleF HeadBounds { get; private set; }
    public PointF Head { get; private set; }
    public float? HeadTurn { get; private set; }
    public PointF Contact { get; private set; }

    protected abstract double PathWidth { get; }

    protected float BeginFrame(Preferences options, float shelter = 0)
    {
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
        HeadTurn = null;
        ground = default;
        breed = options.Coat == Coat.Natural ? null : BreedPigments(options.Breed, options.Anime);
        return inset;
    }

    protected void Anchor(int kind, PointF anchor, float r, float inset = 0)
    {
        anchor.Y += inset;
        if (anchor.X is not (>= 0 and <= 220) || anchor.Y is not (>= 0 and <= 220)) return;
        if (kind == 1 && r is > 0 and <= 110)
        {
            Head = anchor;
            HeadBounds = new(Head.X - r, Head.Y - .87f * r, 2 * r, 1.74f * r);
        }
        if (kind == 2) Contact = anchor;
        if (kind == 3 && float.IsFinite(r))
            ground.Plant(anchor, Math.Clamp(r, 0, 1));
        if (kind == 4 && r is >= -1 and <= 1) HeadTurn = r;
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
        "shorthair" => new(0x889ec5, 0x596d95, 0x49547a, 0x9db3d8),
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
        "quire" => new(0xffebcf, 0xeab197, 0xd76c65, 0xfff8e9),
        "vesper" => new(0x57c6af, 0x267b83, 0x27485e, 0xabf1c6),
        "nib" => new(0x829fc4, 0x506991, 0x38486c, 0xc9dfeb),
        "tamar" => new(0xd98b43, 0xad532d, 0x64322c, 0xffc77a),
        "possum" => new(0x99a6bb, 0x657089, 0x343047, 0xdde8f0),
        "otter" => new(0xb66b42, 0x84412d, 0x583036, 0xedac6e),
        "bao" => new(0xf4a449, 0xbd5c2f, 0x844027, 0xffdc88),
        "clippy" => new(0xb5c1db, 0x677394, 0x434d6b, 0xf5f9ff),
        "dot" => new(0xef1232, 0xc80b2a, 0xae0b27, 0xff8b69),
        "merlin" => new(0x25488f, 0x172862, 0x101844, 0x537dd0),
        "rocky" => anime ? new(0xffef85, 0xefb74e, 0xc27531, 0xfff59f) : new(0xffeb91, 0xe4b753, 0xb3783a, 0xfff2ae),
        "f1" => new(0xc9d6ec, 0x7585a9, 0x455574, 0xf8fdff),
        _ => null
    };

    // Remap only the shared artists' coat pigments. Leave linework, irises,
    // paws, beaks and accessories in their original colors.
    protected Color Tint(double argb, Preferences options)
    {
        var color = Color.FromArgb(unchecked((int)(long)argb));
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
        // Scope shared near-whites to the animal too. For example, Clover's
        // chest highlight is the same color as Skipper's main plumage.
        int dye = breed?.Remap(rgb, fur, shade, stripe, light) ?? (options.Pet, rgb) switch
        {
            (Species.Cat, 0xffa957 or 0xffab64) => fur,
            (Species.Cat, 0xe67b3e or 0xe67554) => shade,
            (Species.Cat, 0xb64b29 or 0xcb5137) => stripe,
            (Species.Cat, 0xffcc85) => light,
            (Species.BlackCat, 0x28273d or 0x353358 or 0x050508 or 0x17152e) => fur,
            (Species.BlackCat, 0x1b192e or 0x23203d or 0x302e45 or 0x403a61) => shade,
            (Species.BlackCat, 0x22202c or 0x302b4a or 0x252334) when options.Guest => shade,
            (Species.BlackCat, 0x504d6b or 0x6d6799 or 0x3a364e or 0x484369) => light,
            (Species.Dog, 0xdf9b58 or 0xf7b263) => fur,
            (Species.Dog, 0xbf7541 or 0xde8246) => shade,
            (Species.Dog, 0x82432f or 0x9a503e) => stripe,
            (Species.Fox, 0xed7937 or 0xff8538) => fur,
            (Species.Fox, 0xc95129 or 0xdc502e) => shade,
            (Species.Fox, 0x54312d or 0x523139) => stripe,
            (Species.Bird, 0x73c9df or 0x79dafe) => fur,
            (Species.Bird, 0x438db9 or 0x519fef) => shade,
            (Species.Bird, 0x326798 or 0x466ac9) => stripe,
            (Species.Bird, 0xc3eff3) => light,
            (Species.Penguin, 0x354771) => fur,
            (Species.Penguin, 0x304066) => shade,
            (Species.Penguin, 0x243052) => stripe,
            (Species.Penguin, 0x516792) => light,
            (Species.Duck, 0xffe06a) => fur,
            (Species.Duck, 0xffcd48) => shade,
            (Species.Duck, 0xffb841 or 0xffba3e) => stripe,
            (Species.Duck, 0xfff19a) => light,
            // Ducky shares pure white with the small highlights on the glasses.
            (Species.Aviator, 0xffffff) when options.Guest && PathWidth > 8 => fur,
            (Species.Aviator, 0xfffdf5) => fur,
            (Species.Aviator, 0xfff9ef or 0xdce9fb) => shade,
            (Species.Aviator, 0xeadfea) => stripe,
            (Species.Bean, 0x9ac551 or 0x9acd51 or 0xa6bd4c or 0xb6d958) => fur,
            (Species.Bean, 0x60973f or 0x68a449 or 0x809639 or 0x7aa940 or 0x739137) => shade,
            (Species.Bean, 0x45723e or 0x4b8442 or 0x647734) => stripe,
            (Species.Bean, 0xdcee79 or 0xddf87a or 0xd9ec71 or 0xeff999 or 0xf6ffb7 or 0xc4e769 or
                0xeefe95 or 0xd8ea83 or 0xe9f694 or 0xe5f594 or 0xedfb94) => light,
            (Species.Octopus, 0xc990ff or 0xbc92df) => fur,
            (Species.Octopus, 0xb37ce4 or 0xb67bef or 0xa279cc or 0x9161c4 or 0xa464ee) => shade,
            (Species.Octopus, 0x9465ba or 0x8152b0) => stripe,
            (Species.Octopus, 0xdea1fb or 0xe1bffd or 0xf6c7ff or 0xead1ff or 0xfaeaff or
                0xe7c5fa or 0xe7c4f6 or 0xf3d3ff or 0xdbb3ee) => light,
            (Species.Rabbit, 0xfff5e9) => fur,
            (Species.Rabbit, 0xefd8d0 or 0xf6e0d8 or 0xf6ded3) => shade,
            (Species.Rabbit, 0xdcafa6 or 0xe6c3bc) => stripe,
            (Species.Rabbit, 0xfffdf5 or 0xfffdf7 or 0xfff9ee or 0xfffdf0 or 0xfffefb or 0xfffef8) => light,
            (Species.Bear, 0xdb8952 or 0xc5804e) => fur,
            (Species.Bear, 0xb56342 or 0xa45e40) => shade,
            (Species.Bear, 0xaf6340) => stripe,
            (Species.Bear, 0xf0ae75) => light,
            (Species.Panda, 0xfff8e9) => fur,
            (Species.Panda, 0xded4d7) => shade,
            (Species.Mouse, 0xdc937a or 0xc78961) => fur,
            (Species.Mouse, 0xac684c or 0xc37267) => shade,
            (Species.Mouse, 0xf6ba8e) => light,
            (Species.Hedgehog, 0xa25b36 or 0xab653a or 0xb36a3c) => fur,
            (Species.Hedgehog, 0x935033 or 0x975237 or 0x925339) => shade,
            (Species.Hedgehog, 0x754330 or 0x85472e or 0x83452d) => stripe,
            (Species.Hedgehog, 0xe69a60) => light,
            _ => rgb
        };
        return Color.FromArgb(color.A, Color.FromArgb(dye));
    }

    // Measure only the drawing. Changing sticker, lift or bedding never
    // moves the pointer target or the clamp against the monitor edge.
    public static Rectangle Measure(ReadOnlySpan<uint> pixels, int size)
    {
        int left = size, top = size, right = 0, bottom = 0;
        for (int y = 0; y < size; y++)
        {
            var row = pixels.Slice(y * size, size);
            int x = row.IndexOfAnyExcept(0u);
            if (x < 0) continue;
            left = Math.Min(left, x);
            right = Math.Max(right, row.LastIndexOfAnyExcept(0u) + 1);
            top = Math.Min(top, y);
            bottom = y + 1;
        }
        return top == size ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right, bottom);
    }

    protected void FinishPixels(Span<uint> pixels, int size, Preferences options, Pose pose,
        float shelter = 0, float inset = 0, float rimShadow = .17f, bool deepShadow = false)
    {
        float scale = size / 220f;
        var body = Measure(pixels, size);
        Bounds = new(body.X / scale, body.Y / scale, body.Width / scale, body.Height / scale);
        FitAnchors(pose);
        if (body.IsEmpty) return;

        float rim = options.Outline ? 1 - shelter : 0;
        float edgeShade = rimShadow * rim + .28f * shelter;
        ground.SetMotion(pose, options.ReducedMotion);
        var footprint = ground.Project(pixels, 0u, size, body, shelter, inset, deepShadow,
            options.Pet is Species.Cat or Species.BlackCat, options.Outline);
        int pad = (int)MathF.Ceiling(7 * scale) + 1;
        var floorBounds = footprint.Area;
        var area = Rectangle.Union(Rectangle.Inflate(body, pad, pad), floorBounds);
        area.Intersect(new Rectangle(0, 0, size, size));
        bool edges = rim > 0 || shelter > 0;
        if (edges) Silhouette(pixels, size, area);
        else area.Intersect(floorBounds);

        for (int y = area.Top; y < area.Bottom; y++)
        {
            bool floorRow = y >= floorBounds.Top && y < floorBounds.Bottom;
            float low = Math.Clamp((y / scale - 103) / 42, 0, 1);
            float light = 1 - shelter * (.045f + .12f * low);
            int index = y * size + area.Left;
            int d = (y - area.Top + 1) * (area.Width + 2) + 1;
            for (int x = area.Left; x < area.Right; x++, index++, d++)
            {
                uint pixel = pixels[index];
                if (shelter > 0 && pixel != 0)
                    pixels[index] = (pixel & 0xff000000) |
                        ((uint)(((pixel >> 16) & 255) * light) << 16) |
                        ((uint)(((pixel >> 8) & 255) * light) << 8) | (uint)((pixel & 255) * light);
                if (pixel >= 0xff000000) continue;

                float cast = floorRow ? footprint.Opacity(x + .5f, y + .5f) : 0;
                float shadow = cast, paper = 0;
                if (edges)
                {
                    float delta = distance[d] - 2.4f * scale;
                    paper = rim * float.ClampNative(1 - delta, 0, 1);
                    float close = float.MaxNative(0, 1 - distance[d] / (7 * scale));
                    shadow = float.MaxNative(shadow, edgeShade * close * close);
                }
                if (paper == 0 && shadow == 0) continue;
                // Destination-over in premultiplied space. Fractional
                // coverage from the ink and whiskers survives both layers.
                float free = 255 - (pixel >> 24);
                float white = free * paper, dark = (free - white) * shadow;
                float floor = deepShadow ? (free - white) * cast : 0;
                float edge = dark - floor;
                pixels[index] += ((uint)(white + dark + .5f) << 24) |
                    ((uint)(white + .157f * edge + GroundShadow.FloorRed / 255f * floor + .5f) << 16) |
                    ((uint)(.988f * white + .114f * edge + GroundShadow.FloorGreen / 255f * floor + .5f) << 8) |
                    (uint)(.965f * white + .153f * edge + GroundShadow.FloorBlue / 255f * floor + .5f);
            }
        }
    }

    // Two-pass chamfer distance from the union of all painted parts. Seed
    // it with fractional coverage so slowly moving curves have a stable rim.
    // All distances are finite, so the native minimum is sufficient here.
    void Silhouette(ReadOnlySpan<uint> pixels, int size, Rectangle area)
    {
        int stride = area.Width + 2, n = stride * (area.Height + 2);
        if (distance.Length < n) distance = new float[(size + 2) * (size + 2)];
        // The forward pass overwrites every interior cell before any
        // neighbour reads it. Only the unpainted border needs a sentinel.
        distance.AsSpan(0, stride).Fill(1000);
        distance.AsSpan(n - stride, stride).Fill(1000);
        int i = 1 + stride;
        for (int y = area.Top; y < area.Bottom; y++, i += 2)
        {
            distance[i - 1] = distance[i + area.Width] = 1000;
            int src = y * size + area.Left;
            for (int x = area.Left; x < area.Right; x++, i++, src++)
            {
                uint alpha = pixels[src] >> 24;
                distance[i] = alpha > 0 ? 1 - alpha / 255f : float.MinNative(
                    1 + float.MinNative(distance[i - 1], distance[i - stride]),
                    1.4142f + float.MinNative(distance[i - stride - 1], distance[i - stride + 1]));
            }
        }
        i = n - stride - 2;
        for (int y = area.Bottom; y > area.Top; y--, i -= 2)
            for (int x = area.Right; x > area.Left; x--, i--)
                if (distance[i] > 1)
                    distance[i] = float.MinNative(distance[i], float.MinNative(
                        1 + float.MinNative(distance[i + 1], distance[i + stride]),
                        1.4142f + float.MinNative(distance[i + stride - 1], distance[i + stride + 1])));
    }
}
