using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

// These are normalized animation weights, independent of the source of the
// pulses. Neither the renderer nor the preview needs any keyboard data.
internal readonly record struct WorkFrame(float Open, float LeftTap = 0, float RightTap = 0,
    float Mouse = 0, float Click = 0, float Slide = 0, int LeftCap = 0, int RightCap = 0);

// A pocket-sized clamshell. The hinge, key travel and wrists share the
// same model coordinates for the Live and Sculpted cameras.
internal sealed class WorkArt : IDisposable
{
    const int Ink = 0x25243b, Pine = 0x18575c, Jade = 0x43c6b5, Mint = 0x9df1cc,
        Gold = 0xffbb49, Ivory = 0xfff4da, Rose = 0xff7769;
    const float Hinge = 105, Back = 135;
    readonly SolidBrush brush = new(Color.Black);
    readonly Pen pen = new(Color.Black) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    readonly GraphicsPath path = new();
    Bitmap? samples;

    public RectangleF Draw(Bitmap frame, Preferences options, Pose pose, WorkFrame work, bool live)
    {
        if (!(work.Open > 0)) return RectangleF.Empty;
        if (pose.ReducedMotion || options.ReducedMotion) work = new(1);

        // At 36% a key is two pixels wide. Resolve its cap and shadow
        // together, with the same sample grid as the pet beneath it.
        var image = frame;
        if (frame.Width <= 264)
        {
            int size = 2 * frame.Width;
            if (samples?.Width != size)
            {
                samples?.Dispose();
                samples = new(size, size, PixelFormat.Format32bppPArgb);
            }
            image = samples;
        }
        using (var g = Graphics.FromImage(image))
        {
            if (image != frame) g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.ScaleTransform(image.Width / 220f, image.Width / 220f);
            Paint(g, options, work, live);
        }
        if (image != frame)
        {
            using var dest = Graphics.FromImage(frame);
            dest.InterpolationMode = InterpolationMode.Bilinear;
            dest.PixelOffsetMode = PixelOffsetMode.Half;
            dest.DrawImage(image, 0, 0, frame.Width, frame.Height);
        }

        // A constant envelope keeps the desktop clamp steady during a tap
        // or a sweep of the mouse, including at the bottom right corner.
        return RectangleF.FromLTRB(64, 105, 171, 166);
    }

    static float Ease(float value)
    {
        float u = Math.Clamp(value, 0, 1);
        return u * u * (3 - 2 * u);
    }

    void Paint(Graphics g, Preferences options, WorkFrame work, bool live)
    {
        float open = Math.Clamp(work.Open, 0, 1);
        float grow = Ease(open / .28f);
        if (grow < .01f) return;
        float unfold = Ease((open - .19f) / .66f);
        float hinge = Hinge + 17 * (1 - unfold);
        float mouse = Ease((open - .56f) / .34f);
        float reach = Math.Clamp(work.Mouse, 0, 1);
        float click = Math.Clamp(work.Click, 0, 1);
        float mx = 153 + 2 * Math.Clamp(work.Slide, -1, 1) - 3 * reach;
        float left = Math.Clamp(work.LeftTap, 0, 1), right = Math.Clamp(work.RightTap, 0, 1) * (1 - reach);
        var hand = Hands(options, live);
        int home = hand.Span > 16 ? 9 : 7;
        int leftCap = work.LeftCap is >= 1 and <= 15 ? work.LeftCap : home;
        int rightCap = work.RightCap is >= 1 and <= 15 ? work.RightCap : home;

        var start = g.Save();
        g.TranslateTransform(110, 144);
        g.ScaleTransform(grow, grow);
        g.TranslateTransform(-110, -144);
        Shadow(g, 107, 158, 22 + 18 * unfold, 5, 44);
        if (mouse > .01f) Mouse(g, mx, mouse, click, options.Outline);
        Half(g, hinge, -1, 0, true, options.Outline, leftCap, left);
        // Rotation about the brass spine foreshortens the leaf to a line.
        // Do not pass a singular transform to GDI+ at the midpoint.
        float a = PI * (1 - unfold);
        float across = Cos(a), rise = -.61f * Sin(a);
        if (Abs(across) > .04f)
            Half(g, hinge, across, rise, across > 0, options.Outline, rightCap, right);
        Box(g, Ink, hinge - 1.45f, Back, 2.9f, 23, 1);
        for (int i = 0; i < 3; i++)
            Box(g, Gold, hinge - 1, Back + 1.4f + 7.6f * i, 2, 4.9f, .7f);
        g.Restore(start);

        float ready = Ease((open - .64f) / .34f);
        if (ready <= .01f) return;
        Hand(g, hand, -1, ready, home, leftCap, left, 0, 0, 0, options);
        Hand(g, hand, 1, ready, home, rightCap, right, reach, mx, click, options);
    }

    void Half(Graphics g, float hinge, float width, float rise, bool face, bool outline, int cap, float tap)
    {
        var save = g.Save();
        using var projection = new Matrix(width, rise, 0, 1, hinge, Back);
        g.MultiplyTransform(projection);
        if (outline) Box(g, 0xfffcf4, -1, -2.1f, 37.5f, 28.3f, 6);
        Box(g, Ink, 0, 0, 34.5f, 24, 4.2f);
        Box(g, Pine, .8f, 1.8f, 32, 20.6f, 3.1f);
        Box(g, Jade, .6f, 1.4f, 32.2f, 18.5f, 3.3f);
        Line(g, Mint, 1, 3, 2, 29, 2);
        if (face)
        {
            Box(g, 0x224552, 1.5f, 2.3f, 30.1f, 16.4f, 2);
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 5; col++)
            {
                bool space = row == 2 && col == 0;
                bool strike = 1 + row * 5 + col == cap;
                float pressure = strike ? Ease((tap - .62f) / .38f) : 0;
                float x = 2.4f + 5.87f * col, y = 3 + 5.15f * row;
                const float w = 4.83f;
                int color = pressure > .5f ? 0xfffa95 : space || strike && tap > .2f ? Gold :
                    col == 4 && row == 0 ? Rose : row == 2 ? Mint : Ivory;
                Box(g, space || strike && tap > .2f ? 0xc26639 : 0x77a6a4, x, y + .9f, w, 3.6f, 1);
                Box(g, color, x, y + pressure, w, 3.45f, 1);
            }
        }
        else
        {
            // Two little enamel leaves are visible only on the closed lid.
            Line(g, Pine, 1.7f, 17, 14, 17, 9);
            Line(g, Pine, 5, 16, 10, 12, 7);
            Line(g, Pine, 5, 18, 10, 22, 7);
            Line(g, Mint, 2.8f, 16, 9, 12, 6);
            Line(g, Gold, 2.8f, 18, 9, 22, 6);
        }
        g.Restore(save);
    }

    void Mouse(Graphics g, float x, float size, float pressure, bool outline)
    {
        var save = g.Save();
        g.TranslateTransform(x, 149);
        g.ScaleTransform(size, size);
        Shadow(g, 1, 9, 11, 4, 54);
        if (outline) Box(g, 0xfffcf4, -10.9f, -13.7f, 21.8f, 26.6f, 10);
        Box(g, Ink, -8.8f, -11.5f, 17.6f, 22.5f, 8.4f);
        Box(g, Pine, -6.9f, -9.8f, 13.8f, 19.1f, 6.8f);
        Box(g, Jade, -6.9f, -9.8f + pressure, 13.8f, 16.5f - pressure, 6.8f);
        Line(g, Mint, 1.4f, -5.3f, -2, -5, 1.2f);
        Line(g, Ink, 1.3f, 0, -10, 0, -1);
        Box(g, Pine, -2.3f, -6.5f, 4.6f, 7.7f, 2.2f);
        Box(g, pressure > .4f ? Ivory : Gold, -1.4f, -5.4f + pressure, 2.8f, 5, 1.4f);
        g.Restore(save);
    }

    enum Shape { Paw, Wing, Flipper, Curl, Pincer, Web }
    readonly record struct HandStyle(int Color, float Span = 10, float Height = 129, float Radius = 7,
        Shape Shape = Shape.Paw, int Arm = -1);

    // The seated artists have different wrist heights and separations.
    // Attach to the end of the existing limb, covering its resting tip
    // behind the back rail. White socks and bare toes retain their pigment.
    static HandStyle Hands(Preferences p, bool live)
    {
        int Dye(int natural)
        {
            if (live && p.CoatColor is { Length: 7 } hex &&
                int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, null, out int rgb)) return rgb;
            return p.Coat switch
            {
                Coat.Midnight => 0x39354f, Coat.Ginger => 0xe98439, Coat.Snow => 0xf5ede5,
                Coat.Cocoa => 0x986047, Coat.Mist => 0x94afbc, _ => natural
            };
        }
        if (live && p.Guest)
        {
            switch (p.Breed)
            {
                // Quire's paper wings stay spread for balance while its
                // golden toes work the keys. Vesper uses the two forelegs.
                case "quire": return new(0xffbf44, 9, 132, 5.5f, Shape.Web);
                case "vesper": return new(0xffbf44, 6, 120, 4.8f, Shape.Flipper, 0x27485e);
                case "nib": return new(0xffb7b0, 7, 124, 5.4f, Arm: Dye(0x829fc4));
                case "tamar": return new(0x64322c, Arm: Dye(0xd98b43));
                case "tiger": return new(0xfff6db, Arm: Dye(0xff913b));
                case "lion": return new(0xffd989, 10, 129, 8, Arm: Dye(0xf6b44f));
                case "persian": return new(0xffffff, Arm: Dye(0xfff8ec));
                case "sphynx": return new(Dye(0xf8b8b0));
                case "shorthair": return new(Dye(0x9eb2d5));
                case "bengal": return new(0xffdd93, Arm: Dye(0xedac57));
                case "fold": return new(0xfff2cf, Arm: Dye(0xdec0a0));
                case "ragdoll": return new(0xfffbf2, Arm: Dye(0xf6e3cc));
                case "munchkin": return new(0xfffbeb, Arm: Dye(0x414361));
                case "bobtail": return new(0xfffbef, Arm: Dye(0xfffbef));
                case "spitz" or "terrier": return new(Ivory, Arm: Dye(0xfffaf2));
                case "collie": return new(Ivory, Arm: Dye(0x404356));
                case "pug": return new(Dye(0xe7bc85));
                case "retriever": return new(Dye(0xefb448));
                case "dachshund": return new(0xf49d57, Arm: Dye(0x603930));
                case "wolf": return new(Ivory, Arm: Dye(0x78859e));
                case "capybara": return new(0x81462f, 12, Arm: Dye(0xcf9058));
                case "hermit": return new(Dye(0xf66b49), 29, 126, 8, Shape.Pincer);
                case "frog": return new(0xffb54a, 15, 132, 7, Shape.Web, Dye(0x72c779));
                case "axolotl": return new(Dye(0xffbac6), 13, 132, 6, Shape.Web);
                case "hamster": return new(0xf9a4a0, 8, 115, 5.6f);
            }
        }
        return p.Pet switch
        {
            Species.Cat => new(Ivory, Arm: Dye(p.Anime ? 0xffab64 : 0xffa957)),
            Species.Dog => new(Ivory, Arm: Dye(p.Anime ? 0xf7b263 : 0xdf9b58)),
            Species.Bean => new(0xffe6b5, 15, 134, 8.3f, Arm: Dye(0xa5bd4c)),
            Species.Octopus => new(Dye(0xb681d9), 10, 129, 7.5f, Shape.Curl),
            Species.Bird => new(Dye(0x438db9), 21, 120, 7, Shape.Wing),
            Species.Finch => new(Dye(0xffd11c), 20, 121, 7, Shape.Wing),
            Species.Aviator => new(Dye(0xfffdf4), 22, 122, 7.5f, Shape.Wing),
            Species.Penguin => new(Dye(0x304066), 22, 122, 7.6f, Shape.Flipper),
            Species.Duck => new(Dye(0xffda58), 22, 122, 7.5f, Shape.Wing),
            Species.Bear => new(0xffda98, 11, 129, 8.7f, Arm: Dye(0xc5804e)),
            Species.Panda => new(0x373044, 10, live ? 126 : 130, 8.5f),
            Species.Rabbit => new(0xffeee9, 11),
            Species.BlackCat => new(Dye(p.Guest ? 0x07070c : p.Anime ? 0x403a61 : 0x302f46)),
            Species.Fox => new(0x542e32, Arm: Dye(p.Anime ? 0xff8538 : 0xed7937)),
            Species.Mouse => new(0xf8a48e, 12, live ? 121 : 129, 5.6f),
            Species.Hedgehog => new(0xc87953, 11, live ? 121 : 129, 6.2f),
            _ => new(Ivory)
        };
    }

    void Hand(Graphics g, HandStyle h, int side, float ready, int home, int cap, float tap,
        float mouse, float mx, float click, Preferences p)
    {
        float r = h.Radius;
        float sx = 110 + side * h.Span, sy = h.Height;
        // Swing sideways before depressing the key, then lift before
        // returning to the home row. At rest all taps share one pose.
        float move = Ease(tap / .77f);
        float column = (home - 1) % 5 + move * ((cap - 1) % 5 - (home - 1) % 5);
        float key = Hinge + side * (4.815f + 5.87f * column);
        float x = key + (mx - 5 - key) * mouse;
        float depth = 5.15f * ((cap - 1) / 5 - 1);
        float y = 137 - .6f * r + (8 + depth) * tap + mouse * (4 + 2 * click) - 5 * Sin(PI * mouse);
        x = sx + (x - sx) * ready;
        y = sy + (y - sy) * ready;
        r *= ready;

        Shadow(g, x, 143, r, 2.9f, 36 + (int)(38 * tap));
        // Taper the seated forearm into the moving pad. Leave the contour
        // open where it joins the coat instead of drawing a second elbow.
        float length = Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy));
        if (length > .5f * r)
        {
            var arm = g.Save();
            g.TranslateTransform(sx, sy);
            g.RotateTransform(-Atan2(x - sx, y - sy) * 180 / PI);
            float bend = side * Min(length * .3f, 4);
            float width = .75f * r;
            brush.Color = ColorOf(h.Arm < 0 ? h.Color : h.Arm);
            if (p.Breed is "vesper" or "nib" or "hamster")
            {
                // Their folded paws rest high, against the chest. Turn
                // those tips into the elbow as the forearms swing down.
                g.FillEllipse(brush, -r, -r, 2 * r, 2 * r);
            }
            path.Reset();
            path.AddBezier(-width, 0, -width, length * .35f, bend - width, length * .58f, -r * .52f, length);
            path.AddLine(-r * .52f, length, r * .52f, length);
            path.AddBezier(r * .52f, length, bend + width, length * .58f, width, length * .35f, width, 0);
            g.FillPath(brush, path);
            SetPen(Ink, 2 * ready);
            g.DrawPath(pen, path);
            g.Restore(arm);
        }
        var save = g.Save();
        g.TranslateTransform(x, y);
        float squash = .12f * Max(tap, mouse * click);
        g.ScaleTransform(side * r / 7 * (1 + squash), r / 7 * (1 - squash));
        g.RotateTransform(-14 * mouse);
        if (p.Mittens)
        {
            int wool = p.Thread switch
            {
                ThreadColor.Berry => 0xde4a68, ThreadColor.Honey => 0xee912a,
                ThreadColor.Sky => 0x488eda, ThreadColor.Plum => 0x9861bf, _ => 0x278772
            };
            path.Reset();
            path.AddBezier(-5, -5, -8, -2, -8, 7, 0, 7);
            path.AddBezier(0, 7, 6, 7, 9, 2, 5, -5);
            path.CloseFigure();
            brush.Color = ColorOf(wool);
            g.FillPath(brush, path);
            SetPen(Ink, 1.8f);
            g.DrawPath(pen, path);
            Line(g, Ink, 6, -4.3f, -5, 4.3f, -5);
            Line(g, Ivory, 3, -4.3f, -5, 4.3f, -5);
            SetPen(Ivory, 1.1f);
            g.DrawBezier(pen, -3, 2, -2, 3, 2, 3, 3, 2);
        }
        else
        {
            path.Reset();
            path.AddBezier(-7, 0, -6, -8, 5, -9, 7, 0);
            switch (h.Shape)
            {
                case Shape.Wing:
                case Shape.Web:
                    path.AddBezier(7, 0, 10, 7, 6, 8, 3, 4);
                    path.AddBezier(3, 4, 4, 10, -2, 10, -2, 5);
                    path.AddBezier(-2, 5, -5, 9, -9, 6, -7, 0);
                    break;
                case Shape.Pincer:
                    path.AddBezier(7, 0, 8, 7, 3, 8, 2, 8);
                    path.AddLine(2, 8, 0, 2);
                    path.AddLine(0, 2, -3, 7);
                    path.AddBezier(-3, 7, -6, 6, -8, 4, -7, 0);
                    break;
                default:
                    path.AddBezier(7, 0, 8, 9, -8, 9, -7, 0);
                    break;
            }
            brush.Color = ColorOf(h.Color);
            g.FillPath(brush, path);
            SetPen(Ink, 2);
            g.DrawPath(pen, path);
            if (h.Shape == Shape.Paw)
                for (int j = -1; j <= 1; j += 2)
                    Line(g, Ink, 1, j * 2, 5.9f, j * 1.6f, 3);
            if (h.Shape == Shape.Curl)
                Line(g, 0xffc4e0, 4, -1, 3, 1, 3);
            Line(g, 0xfff6e4, 1.15f, 2.3f, -2.8f, 3.5f, -1.7f);
        }
        g.Restore(save);
    }

    static Color ColorOf(int rgb) => Color.FromArgb(rgb | unchecked((int)0xff000000));

    void Shadow(Graphics g, float x, float y, float rx, float ry, int alpha)
    {
        brush.Color = Color.FromArgb(alpha, 43, 22, 46);
        g.FillEllipse(brush, x - rx, y - ry, 2 * rx, 2 * ry);
    }

    void Box(Graphics g, int color, float x, float y, float w, float h, float radius)
    {
        brush.Color = ColorOf(color);
        g.FillRoundedRectangle(brush, new RectangleF(x, y, w, h), new SizeF(radius, radius));
    }

    void SetPen(int color, float width)
    {
        pen.Color = ColorOf(color);
        pen.Width = width;
    }

    void Line(Graphics g, int color, float width, float x1, float y1, float x2, float y2)
    {
        SetPen(color, width);
        g.DrawLine(pen, x1, y1, x2, y2);
    }

    public void Dispose()
    {
        brush.Dispose();
        pen.Dispose();
        path.Dispose();
        samples?.Dispose();
    }
}
