using System.Drawing.Drawing2D;
using System.Globalization;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

internal sealed partial class WorkArt
{
    enum Shape { Paw, Wing, Flipper, Curl, Pincer, Web }
    readonly record struct HandStyle(int Color, float Span = 10, float Height = 125, float Radius = 7,
        Shape Shape = Shape.Paw, int Arm = -1);

    // The seated artists have different wrist heights and separations.
    // Attach to the end of the existing limb, covering its resting tip
    // behind the back rail. White socks and bare toes retain their pigment.
    static HandStyle Hands(Preferences p, bool live)
    {
        int Dye(int natural)
        {
            if (p.CoatColor is { Length: 7 } hex && hex[0] == '#' &&
                int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb)) return rgb;
            return p.Coat switch
            {
                Coat.Midnight => 0x39354f, Coat.Ginger => 0xe98439, Coat.Snow => 0xf5ede5,
                Coat.Cocoa => 0x986047, Coat.Mist => 0x94afbc, _ => natural
            };
        }
        if (p.Guest)
        {
            switch (p.Breed)
            {
                case "clippy": return new(Dye(0xb5c1db), 13, 125, 4.4f, Shape.Curl);
                case "dot": return new(Dye(0xef1232), 21, 130, 6.6f, Shape.Flipper);
                case "merlin": return new(0xffbd9f, 21, 119, 5.9f, Arm: Dye(0x25488f));
                case "rocky": return new(Dye(p.Anime ? 0xffef85 : 0xffeb91), 10, 125, 6.2f);
                case "f1": return new(0xfff4da, 17, 128, 8, Shape.Flipper, 0xe33943);
                case "possum": return new(0xffb7b0, 10, 126, 5.8f, Arm: Dye(0x99a6bb));
                case "otter": return new(0x583036, 12, 126, 6.7f, Arm: Dye(0xb66b42));
                case "bao": return new(0xffdc88, 14, 131, 7.5f, Arm: Dye(0xf4a449));
                // Quire balances on its wings and taps with its golden toes.
                case "quire": return new(0xffbf44, 9, 132, 5.5f, Shape.Web);
                case "vesper": return new(0xffbf44, 6, 120, 4.8f, Shape.Flipper, 0x27485e);
                case "nib": return new(0xffb7b0, 7, live ? 124 : 131, 5.4f, Arm: Dye(0x829fc4));
                case "tamar": return new(0x64322c, Arm: Dye(0xd98b43));
                case "tiger": return new(0xfff6db, Arm: Dye(0xff913b));
                case "lion": return new(0xffd989, 10, 129, 8, Arm: Dye(0xf6b44f));
                case "persian": return new(0xffffff, Arm: Dye(0xfff8ec));
                case "sphynx": return new(Dye(0xf8b8b0));
                case "shorthair": return new(Dye(0x9eb2d5));
                case "bengal": return new(0xffdd93, Arm: Dye(0xedac57));
                case "fold": return new(live ? 0xfff2cf : Dye(0xb2b8ca), Arm: Dye(live ? 0xdec0a0 : 0xa7adc2));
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
                case "hamster": return new(0xf9a4a0, 7, live ? 115 : 130, 5.6f);
            }
        }
        return p.Pet switch
        {
            Species.Cat => new(Ivory, 11, 124, 7, Arm: Dye(p.Anime ? 0xffab64 : live ? 0xffa957 : 0xf3a453)),
            Species.Dog => new(Ivory, Arm: Dye(p.Anime ? 0xf7b263 : 0xdf9b58)),
            Species.Bean => new(0xffe6b5, 15, 136, 7.7f),
            Species.Octopus => new(Dye(0xb681d9), 10, 128, 7.5f, Shape.Curl),
            Species.Bird => new(Dye(0x438db9), 21, 120, 7, Shape.Wing),
            Species.Finch => new(Dye(0xffd11c), 20, 121, 7, Shape.Wing),
            Species.Aviator => new(Dye(0xfffdf4), 22, 122, 7.5f, Shape.Wing),
            Species.Penguin => new(Dye(0x304066), 22, 122, 7.6f, Shape.Flipper),
            Species.Duck => new(Dye(0xffda58), 22, 122, 7.5f, Shape.Wing),
            Species.Bear => new(0xffda98, 11, 129, 8.7f, Arm: Dye(0xc5804e)),
            Species.Panda => new(0x373044, 10, live ? 126 : 130, 8.5f),
            Species.Rabbit => new(0xffeee9, 11, 126, 7.4f, Arm: Dye(0xefdacf)),
            Species.BlackCat => new(Dye(p.Guest ? 0x07070c : p.Anime ? 0x403a61 : 0x302f46)),
            Species.Fox => new(0x542e32, Arm: Dye(p.Anime ? 0xff8538 : 0xed7937)),
            Species.Mouse => new(0xf8a48e, 12, live ? 121 : 129, 5.6f),
            Species.Hedgehog => new(0xc87953, 11, live ? 121 : 129, 6.2f),
            _ => new(Ivory)
        };
    }

    void Hand(Graphics g, HandStyle h, int side, float ready, int cap, float tap, float other,
        float mouse, float mx, float click, Preferences p, bool live)
    {
        float sx = 110 + side * h.Span, sy = h.Height;
        var key = CapCenter(side, cap);
        float move = Ease(tap / .7f);
        float pressure = Pressure(tap);
        // Hover above the F and J ridges. The other wrist lifts to balance
        // a strike as the fingertip rides down with its cap.
        var home = CapCenter(side, HomeCap);
        float rest = home.Y - 3 + side * .55f - 1.9f * other;
        float x = home.X + (key.X - home.X) * move;
        float y = rest + (key.Y - rest) * move - 4.2f * Sin(PI * move) + Travel * pressure;
        x += (mx - 3.55f - x) * mouse;
        y += (144.6f + click - y) * mouse - 6.5f * Sin(PI * mouse);
        x = sx + (x - sx) * ready;
        y = sy + (y - sy) * ready;
        float r = h.Radius * ready;
        float squeeze = Max(pressure, mouse * click);
        // Turn the fingertips inward on the two central columns. This
        // leaves space for both wrists without moving either contact.
        float tuck = Ease((9 - Abs(x - Hinge)) / 4) * move;
        float bearing = Math.Clamp((x - sx) * .0175f, -.35f, .35f);
        bearing += (-side * .47f - bearing) * tuck;
        float breadth = r * (1 + .085f * squeeze) * (1 - .14f * tuck);
        float height = r * (1 - .16f * squeeze);
        float wx = x - Sin(bearing) * height, wy = y - Cos(bearing) * height;
        Shadow(g, x, y + .8f + 2.2f * (1 - Max(move, mouse)), r, r * .39f, 24 + (int)(12 * squeeze));
        Shadow(g, x, y + .23f, r * .72f, r * .2f, 28 + (int)(26 * squeeze));
        Arm(g, h, sx, sy, wx, wy, r, side, live);
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(-bearing * 180 / PI);
        g.ScaleTransform(side * breadth / 7, height / 7);
        if (p.Mittens) Mitten(g, p.Thread, side, live);
        else Fingers(g, h, side, live);
        g.Restore(state);
    }

    void Arm(Graphics g, HandStyle h, float sx, float sy, float x, float y, float r, int side, bool live)
    {
        float length = Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy));
        if (length < .3f * r) return;
        var state = g.Save();
        g.TranslateTransform(sx, sy);
        g.RotateTransform(-Atan2(x - sx, y - sy) * 180 / PI);
        float bend = side * Min(length * .25f, r * .58f);
        float bicep = h.Shape == Shape.Wing ? 1.01f * r : .89f * r;
        float wrist = h.Shape == Shape.Pincer ? .41f * r : .56f * r;
        int coat = h.Arm < 0 ? h.Color : h.Arm;
        // Rounded shoulders tuck into the seated coat. Keep the top
        // contour free of ink so there is no extra joint across the wrist.
        path.Reset();
        path.AddBezier(-bicep, 0, -bicep, -.98f * r, bicep, -.98f * r, bicep, 0);
        path.AddBezier(bicep, 0, bicep + bend, length * .33f, wrist + bend, length * .82f, wrist, length);
        path.AddLine(wrist, length, -wrist, length);
        path.AddBezier(-wrist, length, -wrist + bend, length * .82f, -bicep + bend, length * .33f, -bicep, 0);
        int shade = Mix(coat, 0x45203a, live ? .14f : .36f);
        using var gradient = new LinearGradientBrush(new PointF(-side * r * 1.65f, 0),
            new PointF(side * r * 1.65f, 0), ColorOf(Mix(coat, Ivory, live ? .04f : .18f)), ColorOf(shade));
        g.FillPath(gradient, path);
        SetPen(Mix(coat, Ink, live ? .38f : .25f), r * (live ? .12f : .07f));
        g.DrawBezier(pen, bicep, 0, bicep + bend, length * .33f, wrist + bend, length * .82f, wrist, length);
        g.DrawBezier(pen, -wrist, length, -wrist + bend, length * .82f, -bicep + bend, length * .33f, -bicep, 0);
        g.Restore(state);
    }

    void Fingers(Graphics g, HandStyle h, int side, bool live)
    {
        path.Reset();
        path.AddBezier(-6.6f, -6, -6.2f, -15, 5.9f, -15, 6.7f, -6);
        switch (h.Shape)
        {
            case Shape.Wing:
                path.AddBezier(6.7f, -6, 8, 1, 4, 1, 3.4f, -3.4f);
                path.AddBezier(3.4f, -3.4f, 3.7f, 1, -1.8f, 1.7f, -2, -3.4f);
                path.AddBezier(-2, -3.4f, -5.7f, 1.6f, -7.6f, -2.9f, -6.6f, -6);
                break;
            case Shape.Web:
                path.AddBezier(6.7f, -6, 11, -2, 7, .5f, 3.2f, -2.5f);
                path.AddBezier(3.2f, -2.5f, 3.5f, 1.3f, -3.3f, 1.3f, -3, -2.7f);
                path.AddBezier(-3, -2.7f, -7, .4f, -10, -3, -6.6f, -6);
                break;
            case Shape.Pincer:
                path.AddBezier(6.7f, -6, 7, -1, 2.9f, .2f, 0, 0);
                path.AddLine(0, 0, .8f, -5.6f);
                path.AddLine(.8f, -5.6f, -3.7f, -1.1f);
                path.AddBezier(-3.7f, -1.1f, -5.8f, -1.3f, -6.8f, -4, -6.6f, -6);
                break;
            case Shape.Paw:
                path.AddBezier(6.7f, -6, 7.3f, -2.9f, 5.4f, -.2f, 2.4f, -1.1f);
                path.AddBezier(2.4f, -1.1f, 1.3f, .46f, -1.6f, .46f, -2.6f, -1.1f);
                path.AddBezier(-2.6f, -1.1f, -5.1f, -.25f, -7.4f, -2.3f, -6.6f, -6);
                break;
            default:
                path.AddBezier(6.7f, -6, 6.7f, 1.8f, -6.6f, 1.8f, -6.6f, -6);
                break;
        }
        FinishHand(g, h.Color, side, live);
        if (h.Shape == Shape.Paw)
        {
            SetPen(Mix(h.Color, 0x47233a, live ? .56f : .39f), live ? .88f : .67f);
            for (int i = -1; i <= 1; i += 2)
                g.DrawBezier(pen, i * 2.5f, -1.15f, i * 2.2f, -1.4f, i * 2, -2.5f, i * 2.4f, -3.35f);
        }
        if (h.Shape == Shape.Curl)
        {
            Line(g, 0xffc4e0, 2.7f, .45f, -2.9f, 1.3f, -2.9f);
            Line(g, 0xffc4e0, 1.52f, 3.1f, -5.1f, 3.45f, -5.1f);
        }
    }

    void FinishHand(Graphics g, int color, int side, bool live)
    {
        int light = Mix(color, 0xfffae8, live ? .22f : .28f);
        int dark = Mix(color, 0x552636, live ? .12f : .28f);
        brush.Color = ColorOf(dark);
        g.FillPath(brush, path);
        // A simple two-tone wash for the inked artists. The sculpted
        // surface has a rounded highlight facing the scene's key light.
        if (live)
        {
            using var wash = new LinearGradientBrush(new PointF(-side * 2, -12.8f),
                new PointF(side * 2, .9f), ColorOf(light), ColorOf(dark));
            g.FillPath(wash, path);
        }
        else
        {
            using var round = new PathGradientBrush(path)
            {
                CenterPoint = new(-side * 2.3f, -8.1f),
                CenterColor = ColorOf(light),
                SurroundColors = [ColorOf(dark)]
            };
            round.SetSigmaBellShape(.95f);
            g.FillPath(round, path);
        }
        SetPen(Mix(color, Ink, live ? .49f : .34f), live ? .99f : .4f);
        g.DrawPath(pen, path);
        SetPen(Mix(color, 0xffffef, live ? .66f : .48f), live ? .96f : .62f);
        g.DrawBezier(pen, -side * 4, -7.1f, -side * 3.9f, -8.2f, -side * 3, -9.3f, -side * 2, -9.4f);
    }

    void Mitten(Graphics g, ThreadColor thread, int side, bool live)
    {
        int wool = thread switch
        {
            ThreadColor.Berry => 0xde4a68, ThreadColor.Honey => 0xee912a,
            ThreadColor.Sky => 0x488eda, ThreadColor.Plum => 0x9861bf, _ => 0x278772
        };
        path.Reset();
        path.AddBezier(-5, -11, -7.2f, -10.8f, -10.5f, -5.3f, -6.78f, -5.15f);
        path.AddBezier(-6.78f, -5.15f, -5.4f, 2, 6.9f, 2.1f, 6.9f, -6);
        path.AddBezier(6.9f, -6, 6.9f, -12, 1, -12, -5, -11);
        FinishHand(g, wool, side, live);
        Line(g, Mix(wool, Ink, .5f), 4.5f, -4.65f, -11.5f, 4.65f, -11.5f);
        Line(g, Ivory, 3.18f, -4.65f, -11.5f, 4.65f, -11.5f);
        SetPen(Ivory, 1.18f);
        g.DrawBezier(pen, -3, -6, -2, -5.8f, -1.4f, -4, 0, -3.6f);
        g.DrawBezier(pen, 0, -3.6f, .9f, -5.1f, 1.8f, -5.9f, 3, -6.3f);
    }
}
