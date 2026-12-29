using System.ComponentModel;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Moss.Windows;

// Windows composites the premultiplied frame. Only explicitly interactive
// overlays can receive mouse input, and only on nontransparent pixels.
internal class Overlay : NativeWindow, IDisposable
{
    private const int Popup = unchecked((int)0x80000000);
    private const int Topmost = 0x8, Transparent = 0x20, ToolWindow = 0x80;
    private const int Layered = 0x80000, NoActivate = 0x08000000;
    private const int WmMouseActivate = 0x21, WmNcHitTest = 0x84, WmDpiChanged = 0x02E0;
    private const int UlwAlpha = 2;

    private readonly BitmapData pixels = new();
    private nint dc, dib, original, bits;
    private Size size;
    private bool visible;
    private readonly bool interactive;

    public Overlay(bool interactive = false)
    {
        this.interactive = interactive;
        CreateHandle(new CreateParams
        {
            Caption = "Moss",
            Style = Popup,
            ExStyle = Layered | (interactive ? 0 : Transparent) | ToolWindow | NoActivate | Topmost,
            Width = 1,
            Height = 1
        });
        dc = CreateCompatibleDC(0);
        if (dc == 0)
        {
            var error = new Win32Exception();
            DestroyHandle();
            throw error;
        }
    }

    public void Show(Bitmap frame, Point topLeft, byte opacity)
    {
        ObjectDisposedException.ThrowIf(dc == 0, this);
        if (opacity == 0)
        {
            Hide();
            return;
        }

        Prepare(frame);
        Present(topLeft, size, opacity);
    }

    protected Size FrameSize => size;
    protected unsafe Span<uint> FramePixels => new((void*)bits, checked(size.Width * size.Height));

    protected void Prepare(Bitmap frame)
    {
        ObjectDisposedException.ThrowIf(dc == 0, this);
        if (frame.Size != size) ResizeBuffer(frame.Size);
        CopyPixels(frame);
    }

    // Long pulls can span the entire monitor. Paint straight into the
    // DIB instead of allocating and copying another full-sized bitmap.
    // Grow in blocks and release the large buffer after the cord retracts.
    internal void PaintLayer(Rectangle bounds, Action<Graphics> draw)
    {
        ObjectDisposedException.ThrowIf(dc == 0, this);
        // Compare rounded capacities, or a parked bulb just over one
        // block wide would repeatedly allocate the same small surface.
        var fit = new Size((bounds.Width + 127) & ~127, (bounds.Height + 127) & ~127);
        var capacity = new Size(Math.Max(size.Width, fit.Width), Math.Max(size.Height, fit.Height));
        if ((long)capacity.Width * capacity.Height > 4L * fit.Width * fit.Height)
            ResizeBuffer(fit);
        else if (capacity != size) ResizeBuffer(capacity);
        using (var frame = new Bitmap(bounds.Width, bounds.Height, size.Width * 4,
                   PixelFormat.Format32bppPArgb, bits))
        using (var g = Graphics.FromImage(frame))
        {
            g.Clear(Color.Transparent);
            draw(g);
        }
        Present(bounds.Location, bounds.Size, 255);
    }

    protected interface IHitMask
    {
        bool Contains(Point screen);
    }

    // The head and earcups change bounds as the pet turns. Reuse one
    // top-down DIB and update only the visible rectangle at its actual pitch.
    protected void ShowMask<T>(Rectangle bounds, T mask, Rectangle previous = default) where T : struct, IHitMask
    {
        ObjectDisposedException.ThrowIf(dc == 0, this);
        if (bounds.Width > size.Width || bounds.Height > size.Height)
            ResizeBuffer(new Size(Math.Max(size.Width, checked(bounds.Width + 15) & ~15),
                Math.Max(size.Height, checked(bounds.Height + 15) & ~15)));

        // Layered windows pass zero-alpha pixels through to other processes.
        // Match the exact same pixel centers as HitTest, with no antialias halo.
        // A new pose may blink or change color without changing a single
        // hit pixel. Compare against the last mask in the DIB as we go.
        bool changed = bounds.Size != previous.Size;
        var pixels = FramePixels;
        for (int y = 0; y < bounds.Height; y++)
        {
            var row = pixels.Slice(y * size.Width, bounds.Width);
            for (int x = 0; x < bounds.Width; x++)
            {
                uint value = mask.Contains(new(bounds.Left + x, bounds.Top + y)) ? 0x01010101u : 0;
                if (row[x] == value) continue;
                row[x] = value;
                changed = true;
            }
        }
        if (changed) Present(bounds.Location, bounds.Size, 255);
        else if (bounds.Location != previous.Location) Move(bounds.Location);
    }

    protected void Present(Point topLeft, Size frameSize, byte opacity)
    {
        var blend = new BlendFunction { ConstantAlpha = opacity, AlphaFormat = 1 };
        var source = Point.Empty;
        if (!UpdateLayeredWindow(Handle, 0, in topLeft, in frameSize, dc, in source, 0, in blend, UlwAlpha))
            throw new Win32Exception();

        if (!visible)
        {
            ShowWindow(Handle, 8); // SW_SHOWNA, preserving the exact position and focus
            visible = true;
        }
    }

    public void Move(Point position)
    {
        const uint NoSize = 1, NoZOrder = 4, NoActivatePosition = 16;
        if (visible)
            SetWindowPos(Handle, 0, position.X, position.Y, 0, 0, NoSize | NoZOrder | NoActivatePosition);
    }

    public virtual void Hide()
    {
        if (!visible) return;
        ShowWindow(Handle, 0);
        visible = false;
    }

    protected override void WndProc(ref Message message)
    {
        switch (message.Msg)
        {
            case WmNcHitTest:
                message.Result = interactive ? 1 : -1; // HTCLIENT or HTTRANSPARENT
                return;
            case 0x0020 when interactive: // WM_SETCURSOR
                Cursor.Current = Cursors.Hand;
                message.Result = 1;
                return;
            case WmMouseActivate:
                message.Result = 3; // MA_NOACTIVATE
                return;
            case WmDpiChanged:
                // The next frame already uses the cursor monitor's physical
                // pixels. Applying Windows' suggested rectangle would rescale twice.
                message.Result = 0;
                return;
        }
        base.WndProc(ref message);
    }

    private void ResizeBuffer(Size next)
    {
        var info = new BitmapInfoHeader
        {
            Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
            Width = next.Width,
            Height = -next.Height, // top-down, uncompressed BGRA
            Planes = 1,
            BitCount = 32
        };
        nint replacement = CreateDIBSection(dc, in info, 0, out var address, 0, 0);
        if (replacement == 0) throw new Win32Exception();

        nint previous = SelectObject(dc, replacement);
        if (previous == 0)
        {
            var error = new Win32Exception();
            DeleteObject(replacement);
            throw error;
        }
        if (dib == 0) original = previous;
        else DeleteObject(previous);
        dib = replacement;
        bits = address;
        size = next;
    }

    private unsafe void CopyPixels(Bitmap frame)
    {
        var area = new Rectangle(Point.Empty, size);
        frame.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb, pixels);
        try
        {
            int row = checked(size.Width * 4);
            if (pixels.Stride == row)
            {
                long length = (long)row * size.Height;
                Buffer.MemoryCopy((void*)pixels.Scan0, (void*)bits, length, length);
            }
            else
            {
                for (int y = 0; y < size.Height; y++)
                    Buffer.MemoryCopy((byte*)pixels.Scan0 + y * pixels.Stride, (byte*)bits + y * row, row, row);
            }
        }
        finally
        {
            frame.UnlockBits(pixels);
        }
    }

    public virtual void Dispose()
    {
        if (dc == 0) return;
        Hide();
        if (dib != 0)
        {
            SelectObject(dc, original);
            DeleteObject(dib);
        }
        DeleteDC(dc);
        dc = 0;
        DestroyHandle();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte Operation, Flags, ConstantAlpha, AlphaFormat;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, ImageSize;
        public int XPelsPerMeter, YPelsPerMeter;
        public uint ColorsUsed, ColorsImportant;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(nint window, nint targetDC, in Point position,
        in Size size, nint sourceDC, in Point source, uint color, in BlendFunction blend, int flags);
    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint CreateDIBSection(nint dc, in BitmapInfoHeader info, uint usage,
        out nint address, nint section, uint offset);
    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint dc);
}
