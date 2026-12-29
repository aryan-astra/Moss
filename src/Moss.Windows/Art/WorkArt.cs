using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Moss.Core;
using static System.MathF;

namespace Moss.Windows;

// These are normalized animation weights, independent of the source of the
// pulses. Neither the renderer nor the preview needs any keyboard data.
internal readonly record struct WorkFrame(float Open, float LeftTap = 0, float RightTap = 0,
    float Mouse = 0, float Click = 0, float Slide = 0, int LeftCap = 0, int RightCap = 0);

// A pocket-sized clamshell. The hinge, key travel and wrists share the
// same model coordinates for the Live and Sculpted cameras.
internal sealed partial class WorkArt : IDisposable
{
    const int Ink = 0x25243b, Pine = 0x18575c, Jade = 0x43c6b5, Mint = 0x9df1cc,
        Gold = 0xffbb49, Ivory = 0xfff4da, Rose = 0xff7769;
    const float Hinge = 104, Back = 134, Width = 40, Flare = .075f, Travel = .92f;
    const int HomeCap = 14; // F and J
    Font? legend;
    readonly StringFormat centered = new(StringFormat.GenericTypographic)
        { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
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
            Paint(g, options, work, live, frame.Width >= 500);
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
        return RectangleF.FromLTRB(58, 105, 174, 168);
    }

    static float Ease(float value)
    {
        float u = Math.Clamp(value, 0, 1);
        return u * u * (3 - 2 * u);
    }

    // Coordinates face the viewer. From top to bottom the rows are numbers,
    // QWERTY, home, Z and Space. Columns count outward from the hinge.
    static PointF Key(int side, int cap)
    {
        if (cap == WorkKey.Space) return new(11.15f, 23);
        int row = (cap - 1) / 6, column = (cap - 1) % 6;
        float stagger = side * (row - 1.5f) * .34f;
        return new(5.1f + 5.95f * column + stagger, 3.85f + 4.75f * row);
    }

    internal static PointF CapCenter(int side, int cap)
    {
        var key = Key(side, cap);
        return new(Hinge + side * (key.X + Flare * (key.Y - 13)), Back + key.Y);
    }

    void Paint(Graphics g, Preferences p, WorkFrame work, bool live, bool legends)
    {
        float open = Math.Clamp(work.Open, 0, 1);
        float grow = Ease(open / .28f);
        if (grow < .01f) return;
        float unfold = Ease((open - .19f) / .66f);
        float hinge = Hinge + 19 * (1 - unfold);
        float mouse = Ease((open - .56f) / .34f);
        float reach = Math.Clamp(work.Mouse, 0, 1);
        float click = Math.Clamp(work.Click, 0, 1);
        float mx = 159 + 2.5f * Math.Clamp(work.Slide, -1, 1) - 1.5f * reach;
        float left = Math.Clamp(work.LeftTap, 0, 1), right = Math.Clamp(work.RightTap, 0, 1) * (1 - reach);
        var hand = Hands(p, live);
        int leftCap = work.LeftCap is >= 1 and <= WorkKey.Space ? work.LeftCap : HomeCap;
        int rightCap = work.RightCap is >= 1 and <= WorkKey.Space ? work.RightCap : HomeCap;
        bool flat = unfold == 1;

        var start = g.Save();
        g.TranslateTransform(110, 145);
        g.ScaleTransform(grow, grow);
        g.TranslateTransform(-110, -145);
        Shadow(g, 105, 161, 24 + 20 * unfold, 5.7f, 35);
        Shadow(g, 105, 162, 20 + 21 * unfold, 3.9f, 50);
        if (mouse > .01f) Mouse(g, mx, mouse, click, p.Outline, live);
        Half(g, hinge, -1, 0, -1, p.Outline, live, legends, leftCap, left, flat);
        // Avoid a singular GDI+ transform as the cover passes edge-on.
        float angle = PI * (1 - unfold), across = Cos(angle), rise = -.61f * Sin(angle);
        if (Abs(across) > .04f)
            Half(g, hinge, across, rise, 1, p.Outline, live, legends, rightCap, right, flat);
        Box(g, live ? Ink : 0x604236, hinge - 1.3f, Back + .6f, 2.6f, 27.3f, 1);
        for (int i = 0; i < 3; i++)
        {
            float y = Back + 1.7f + i * 9.2f;
            Shell(g, Gold, 0xb86b36, hinge - 1.1f, y, 2.2f, 6.4f, .7f);
            Line(g, 0xffe8a1, .56f, hinge - .5f, y + .7f, hinge - .5f, y + 4.7f);
        }
        if (flat)
        {
            // The two halves lock across the hinge. Either paw can depress
            // the entire bar while the other starts its next stroke.
            float space = Max(leftCap == WorkKey.Space ? left : 0, rightCap == WorkKey.Space ? right : 0);
            Keycap(g, 0, WorkKey.Space, space, live, legends);
        }
        g.Restore(start);

        float ready = Ease((open - .66f) / .31f);
        if (ready <= .02f) return;
        Hand(g, hand, -1, ready, leftCap, left, right, 0, 0, 0, p, live);
        Hand(g, hand, 1, ready, rightCap, right, left, reach, mx, click, p, live);
    }

    void Half(Graphics g, float hinge, float width, float rise, int side, bool outline,
        bool live, bool legends, int cap, float tap, bool flat)
    {
        var save = g.Save();
        using var projection = new Matrix(width, rise, width * Flare, 1, hinge - 13 * width * Flare, Back);
        g.MultiplyTransform(projection);
        if (outline) Box(g, 0xfffcf4, -1.1f, -2, Width + 3.25f, 33.8f, 6.1f);
        int edge = live ? Ink : 0x144046;
        Box(g, edge, 0, 0, Width, 29.8f, 4);
        Shell(g, Pine, live ? 0x1a6768 : 0x12505a, .25f, 1.8f, Width - 1.2f, 26.9f, 3.7f);
        Shell(g, live ? 0x71dac0 : 0xaeebcb, live ? 0x36bba8 : 0x238581, .3f, .86f, Width - 1.35f, 26, 3.45f);
        Line(g, 0xe2ffda, .67f, 27, 1.28f, 34.9f, 1.28f);
        if (side < 0 || width > 0)
        {
            Box(g, live ? 0x244858 : 0x12383d, 1.67f, 1.67f, 35.96f, 24, 2.2f);
            int last = flat ? WorkKey.Space - 1 : WorkKey.Space;
            for (int index = 1; index <= last; index++)
                Keycap(g, side, index, index == cap ? tap : 0, live, legends);
            // Two wide modifier keys and a tiny paired status light.
            for (int i = 0; i < 2; i++)
            {
                float x = 21.1f + 6.38f * i;
                Box(g, 0x2f8989, x, 21.9f, 5.55f, 3.25f, 1);
                Box(g, Mint, x, 21.18f, 5.55f, 3.13f, 1);
            }
            Line(g, tap > .5f ? 0xffffcd : Gold, 1.22f, 34.9f, 22, 35.6f, 22);
            Line(g, Jade, 1.22f, 34.9f, 24, 35.6f, 24);
            // Carry the active column's light onto the bevel. At desktop
            // scale the toe can hide almost all of the key itself.
            if (tap > .4f)
            {
                float x = Key(side, cap).X;
                Line(g, Mix(Pine, 0xffda6c, Ease((tap - .4f) / .4f)), 1.16f, x - 1.5f, 27.7f, x + 1.5f, 27.7f);
            }
        }
        else
        {
            Line(g, Pine, 1.5f, 19, 19, 19, 13);
            Line(g, Pine, 6, 18, 15, 13, 12);
            Line(g, Pine, 6, 20, 14, 25, 10);
            Line(g, Mint, 4, 18, 14, 13, 11);
            Line(g, Gold, 4, 20, 13, 25, 9);
        }
        g.Restore(save);
    }

    void Keycap(Graphics g, int side, int cap, float tap, bool live, bool legends)
    {
        var key = Key(side, cap);
        float pressure = Pressure(tap);
        bool bar = cap == WorkKey.Space, outer = cap % 6 == 0, accent = outer && (cap == 6 || side > 0 && cap == 18);
        float w = bar ? 17.74f : 5.12f;
        if (side == 0)
        {
            // The joined bar spans both contacts in screen coordinates.
            w += 2 * (CapCenter(1, cap).X - Hinge);
            key = new(Hinge, Back + key.Y);
        }
        float x = key.X - w / 2, y = key.Y - 1.66f;
        int top = bar ? Gold : accent ? Rose : outer ? Mint : cap <= 6 ? 0xbbeedf : Ivory;
        int baseColor = bar || accent ? 0xaa5238 : outer ? 0x328385 : 0x82a6a6;
        if (tap > .15f)
        {
            float glow = Ease((tap - .15f) / .45f);
            top = Mix(top, 0xffd740, glow);
            baseColor = Mix(baseColor, 0xf58f36, glow);
            Box(g, Mix(0x345260, 0xffbc31, glow), x - .55f, y - .3f, w + 1.1f, 4.93f, 1.2f);
        }
        Box(g, baseColor, x, y + Travel, w, 3.33f, 1);
        y += pressure * Travel;
        if (live) Box(g, top, x, y, w, 3.33f, 1);
        else Shell(g, Mix(top, 0xfffaed, .27f), Mix(top, 0x5c6a75, .18f), x, y, w, 3.33f, 1);
        if (pressure > .01f)
            Line(g, 0xfffaac, .65f, x + .46f, y + 2.85f, x + w - .46f, y + 2.85f);
        else if (cap == HomeCap)
            Line(g, 0xb39975, .4f, x + w * .35f, y + 2.66f, x + w * .65f, y + 2.66f);
        if (bar)
        {
            // Engraved space symbol in the gap between the thumbs.
            Line(g, 0xfff0b0, .53f, key.X - 3, y + 2.2f, key.X + 3, y + 2.2f);
            for (int i = -1; i <= 1; i += 2)
                Line(g, 0xfff0b0, .53f, key.X + i * 3, y + 2.2f, key.X + i * 3, y + 1.2f);
            return;
        }
        if (!legends)
        {
            if (cap <= 5) Line(g, Pine, 1.05f, key.X - .18f, y + 1.6f, key.X + .18f, y + 1.6f);
            return;
        }
        // Reverse the local reflection so the left legends read normally.
        const string left = "54321×TREWQ⇥GFDSA⇪BVCXZ↑";
        const string right = "67890←YUIOP[HJKL;↵NM,./↑";
        legend ??= new("Segoe UI", 3.3f, FontStyle.Bold, GraphicsUnit.Pixel);
        var state = g.Save();
        g.TranslateTransform(key.X, y + 1.56f);
        g.ScaleTransform(side, 1);
        brush.Color = ColorOf(accent ? 0x743d3e : 0x2d5353);
        g.DrawString((side < 0 ? left : right)[cap - 1].ToString(), legend, brush, 0, 0, centered);
        g.Restore(state);
    }

    void Mouse(Graphics g, float x, float size, float pressure, bool outline, bool live)
    {
        var save = g.Save();
        g.TranslateTransform(x, 149);
        g.ScaleTransform(size, size);
        Shadow(g, 1, 10.9f, 11.2f, 4, 45);
        Shadow(g, 0, 11.6f, 8.9f, 2.6f, 54);
        if (outline) Box(g, 0xfffcf4, -11.2f, -14.45f, 22.4f, 28.9f, 10.85f);
        Box(g, live ? Ink : 0x143b44, -9.15f, -12.45f, 18.3f, 24.9f, 9);
        Shell(g, Pine, 0x186775, -8, -11, 16, 22.1f, 8);
        Shell(g, live ? 0x67dfc0 : 0xbdf4d4, live ? Jade : 0x249687, -8, -11.3f, 16, 20.1f, 7.9f);
        if (pressure > .01f)
            Box(g, Mix(Jade, Mint, pressure), -7.2f, -10 + pressure, 6.5f, 8.7f - pressure, 3);
        SetPen(Pine, .86f);
        g.DrawBezier(pen, -7.8f, -1, -4, 1, 4, 1, 7.8f, -1);
        Line(g, Pine, .96f, 0, -11, 0, -1);
        Box(g, 0x224051, -2, -8.9f, 4, 7.9f, 2);
        Shell(g, pressure > .4f ? Ivory : 0xffdc75, Gold, -1.25f, -8 + pressure, 2.5f, 5.6f, 1.25f);
        Line(g, Ivory, .56f, -.65f, -6.6f + pressure, .65f, -6.6f + pressure);
        SetPen(0xc4f6d8, .9f);
        g.DrawBezier(pen, -5.95f, 1.5f, -5.7f, 4, -4, 5.5f, -2.8f, 6);
        Line(g, Pine, 1.6f, -.3f, 5.15f, -1.75f, 4.25f);
        Line(g, Pine, 1.6f, .3f, 5.15f, 1.85f, 3.45f);
        g.Restore(save);
    }

    static float Pressure(float tap) => Ease((tap - .7f) / .3f);

    static int Mix(int a, int b, float t)
    {
        int Channel(int shift) => (int)(((a >> shift) & 255) * (1 - t) + ((b >> shift) & 255) * t);
        return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
    }

    void Shell(Graphics g, int top, int bottom, float x, float y, float w, float h, float radius)
    {
        using var shade = new LinearGradientBrush(new PointF(x, y - .1f), new PointF(x, y + h + .1f),
            ColorOf(top), ColorOf(bottom));
        g.FillRoundedRectangle(shade, new RectangleF(x, y, w, h), new SizeF(radius, radius));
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
        legend?.Dispose();
        centered.Dispose();
        brush.Dispose();
        pen.Dispose();
        path.Dispose();
        samples?.Dispose();
    }
}
