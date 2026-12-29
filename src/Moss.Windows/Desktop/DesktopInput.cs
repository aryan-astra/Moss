using System.Numerics;
using System.Runtime.InteropServices;
using Moss.Core;

namespace Moss.Windows;

// This message-only window and Read run on the WinForms thread. A raw mouse
// packet can arrive between two low-rate idle frames, including a whole click.
internal sealed class DesktopInput : NativeWindow, IDisposable
{
    private const int WmInput = 0x00ff, WmHotkey = 0x0312, ToggleId = 1;
    private const uint InputSink = 0x100, Remove = 1, RidInput = 0x10000003;
    private const uint AltCtrlShiftNoRepeat = 0x4007;
    private const ushort LeftDown = 1, RightDown = 4, MiddleDown = 16, Wheels = 0x0c00;
    private const uint CursorShowing = 1;

    private readonly OutputVolume volume = new();
    private readonly PointerDisplay display = new();
    private readonly EditMonitor edits = new();
    private readonly bool registeredMouse;
    private readonly nint wait = Cursors.WaitCursor.Handle, working = Cursors.AppStarting.Handle;
    private Buttons previousHeld;
    private PressBuffer presses;
    private int wheel;
    private Point position;
    private bool mouseActivity;
    private uint? lastInput;
    private long lastMouse, typingUntil;

    public Rectangle WorkArea => display.WorkArea;
    public Rectangle MonitorBounds => display.Bounds;
    public float DpiScale => display.DpiScale;
    public int RefreshRate => display.RefreshRate;
    public bool Fullscreen => display.Fullscreen;
    public bool Typing { get; private set; }
    public bool Available { get; private set; }
    public bool HiddenPointer { get; private set; }
    public EditFocus Edit { get; private set; }
    public bool HotkeyRegistered { get; }
    public event Action? ToggleRequested;
    public event Action? PointerActivity;

    public DesktopInput()
    {
        CreateHandle(new CreateParams { Parent = -3 }); // HWND_MESSAGE
        registeredMouse = RegisterMouse(InputSink, Handle);
        HotkeyRegistered = RegisterHotKey(Handle, ToggleId, AltCtrlShiftNoRepeat, (uint)Keys.M);
    }

    public PointerSample Discard()
    {
        var sample = Read();
        presses.Discard(previousHeld);
        typingUntil = 0;
        Typing = false;
        return new(sample.Position);
    }

    public PointerSample Read(bool workAlong = false, bool hideFullscreen = true)
    {
        ObjectDisposedException.ThrowIf(Handle == 0, this);
        long now = Environment.TickCount64;
        var cursor = new CursorInfo { Size = (uint)Marshal.SizeOf<CursorInfo>() };
        bool accessible = GetCursorInfo(ref cursor);
        Available = accessible && (cursor.Flags & CursorShowing) != 0;
        // Some editors hide the mouse during typing. Never treat touch/pen
        // suppression, an inaccessible cursor or another desktop as hidden.
        HiddenPointer = workAlong && accessible && cursor.Flags == 0 && EditWindow.OnInputDesktop();
        bool busy = Available && (cursor.Handle == wait || cursor.Handle == working);
        var held = accessible ? ReadButtons() : Buttons.None;
        if (accessible)
        {
            mouseActivity |= cursor.Position != position || held != previousHeld;
            position = cursor.Position;
            display.Update(position, now, hideFullscreen);
        }

        bool changed = volume.Changed(now);
        bool pulse = DetectTyping(changed, out now);
        if (workAlong && !display.Fullscreen && (Available || HiddenPointer))
            Edit = edits.Read(now, pulse, mouseActivity || changed || held != Buttons.None);
        else ResetWork();
        var buttons = LogicalButtons(presses.Eligible(held), previousHeld, presses.Take(held), SystemInformation.MouseButtonsSwapped);
        var sample = new PointerSample(new Vector2(position.X, position.Y), buttons.Held,
            buttons.Pressed, wheel, busy, changed);
        previousHeld = held;
        mouseActivity = false;
        wheel = 0;
        return sample;
    }

    // WM_INPUT and GetAsyncKeyState can report the same down on successive
    // frames. A real second down has a release between the two. Keep that
    // repeat even when both complete clicks arrive during a single idle tick.
    internal struct PressBuffer
    {
        private Buttons down, pending, repeated, ignored;

        // Paused and menu clicks can span several input ticks. Drain both
        // queues and ignore depressed switches through their next release.
        public void Discard(Buttons held)
        {
            down = ignored = held;
            pending = repeated = Buttons.None;
        }

        public readonly Buttons Eligible(Buttons held) => held & ~ignored;

        public void Add(ushort flags)
        {
            Buttons edge = Decode(flags) & ~down;
            repeated |= edge & pending;
            pending |= edge;
            var released = Decode(flags >> 1);
            down = (down | edge) & ~released;
            ignored &= ~released;
        }

        public Buttons Take(Buttons held)
        {
            var current = pending;
            pending = repeated;
            repeated = Buttons.None;
            down = held;
            ignored &= held;
            return current;
        }

        // Each physical button has adjacent down/up bits in RAWMOUSE.
        private static Buttons Decode(int flags) =>
            ((flags & LeftDown) != 0 ? Buttons.Left : Buttons.None) |
            ((flags & RightDown) != 0 ? Buttons.Right : Buttons.None) |
            ((flags & MiddleDown) != 0 ? Buttons.Middle : Buttons.None);
    }

    // Keep both physical streams in the same coordinate system until the
    // edges are merged. PlayTarget receives logical WM_LBUTTONDOWN messages.
    internal static (Buttons Held, Buttons Pressed) LogicalButtons(
        Buttons held, Buttons previous, Buttons rawPressed, bool swapped)
    {
        Buttons edges = rawPressed | (held & ~previous);
        return swapped ? (Swap(held), Swap(edges)) : (held, edges);

        static Buttons Swap(Buttons physical)
        {
            Buttons logical = physical & ~(Buttons.Left | Buttons.Right);
            if ((physical & Buttons.Left) != 0) logical |= Buttons.Right;
            if ((physical & Buttons.Right) != 0) logical |= Buttons.Left;
            return logical;
        }
    }

    public void ResetWork()
    {
        Edit = default;
        edits.Reset();
    }

    private bool DetectTyping(bool volumeChanged, out long now)
    {
        // Read the anonymous session timestamp before sampling its age. An
        // input arriving during display or audio polling would otherwise look
        // like a future event, and the next frame would never see it again.
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        bool available = GetLastInputInfo(ref info);
        now = Environment.TickCount64;
        if (mouseActivity || volumeChanged || !(Available || HiddenPointer))
        {
            lastMouse = now;
            typingUntil = 0;
        }
        bool pulse = false;
        if (available)
        {
            if (lastInput.HasValue && lastInput != info.Time && now - lastMouse > 80)
            {
                pulse = Fresh(lastInput.Value, info.Time, now);
                if (pulse) typingUntil = now + 850;
            }
            lastInput = info.Time;
        }
        else lastInput = null;
        Typing = now < typingUntil;
        return pulse;
    }

    // The session timestamp is a 32-bit tick count. Reject late and
    // out-of-order notifications while accepting the normal wrap at 49 days.
    internal static bool Fresh(uint previous, uint current, long now) =>
        unchecked((int)(current - previous)) > 0 && unchecked((uint)now - current) <= 180;

    private static Buttons ReadButtons()
    {
        // Only the three mouse buttons. Polling reconciles drag releases if
        // raw input is unavailable or Windows switched to a secure desktop.
        var held = Buttons.None;
        if (GetAsyncKeyState((int)Keys.LButton) < 0) held |= Buttons.Left;
        if (GetAsyncKeyState((int)Keys.RButton) < 0) held |= Buttons.Right;
        if (GetAsyncKeyState((int)Keys.MButton) < 0) held |= Buttons.Middle;
        return held;
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmHotkey && message.WParam == ToggleId)
        {
            ToggleRequested?.Invoke();
            return;
        }
        if (message.Msg == WmInput) ReadMouse(message.LParam);
        base.WndProc(ref message); // DefWindowProc releases foreground raw input.
    }

    private unsafe void ReadMouse(nint handle)
    {
        uint bytes = (uint)sizeof(MousePacket);
        if (GetRawInputData(handle, RidInput, out var packet, ref bytes, (uint)sizeof(RawHeader))
            != sizeof(MousePacket) || packet.Header.Type != 0 ||
            !MouseActivity(packet.Flags, packet.ButtonFlags, packet.RawButtons, packet.X, packet.Y)) return;

        bool first = !mouseActivity;
        mouseActivity = true;
        ushort flags = packet.ButtonFlags;
        presses.Add(flags);
        if ((flags & Wheels) != 0) wheel += packet.ButtonData;
        // A high-polling-rate mouse can deliver many packets between frames.
        // Only the first needs to wake the idle animation clock.
        if (first) PointerActivity?.Invoke();
    }

    // Empty relative packets must not continuously cancel the edit window or
    // wake the animation clock. Absolute (0,0) can be a real move.
    internal static bool MouseActivity(ushort flags, ushort buttons, uint rawButtons, int x, int y) =>
        (flags & 1) != 0 || buttons != 0 || rawButtons != 0 || x != 0 || y != 0;

    private static bool RegisterMouse(uint flags, nint target)
    {
        var mouse = new RawDevice { UsagePage = 1, Usage = 2, Flags = flags, Target = target };
        return RegisterRawInputDevices(in mouse, 1, (uint)Marshal.SizeOf<RawDevice>());
    }

    public void Dispose()
    {
        if (Handle == 0) return;
        edits.Dispose();
        if (HotkeyRegistered) UnregisterHotKey(Handle, ToggleId);
        if (registeredMouse) RegisterMouse(Remove, 0);
        DestroyHandle();
        volume.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorInfo
    {
        public uint Size, Flags;
        public nint Handle;
        public Point Position;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size, Time;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawDevice
    {
        public ushort UsagePage, Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawHeader
    {
        public uint Type, Size;
        public nint Device, Param;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MousePacket
    {
        public RawHeader Header;
        public ushort Flags, Padding;
        public ushort ButtonFlags;
        public short ButtonData;
        public uint RawButtons;
        public int X, Y;
        public uint Extra;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorInfo(ref CursorInfo cursor);
    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int button);
    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(in RawDevice device, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint handle, uint command, out MousePacket data,
        ref uint size, uint headerSize);
}
