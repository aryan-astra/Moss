using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Moss.Windows;

// WM_TIMER cannot run faster than a 10 ms interval. During motion a
// one-shot waitable timer posts to this UI thread instead. Only the UI
// can arm the next frame, so blocked rendering never queues catch-up work.
internal sealed class FrameClock : NativeWindow, IDisposable
{
    private const int FrameMessage = 0x8001; // WM_APP + 1
    private readonly System.Windows.Forms.Timer idle = new();
    private Alarm? alarm;
    private ManualResetEvent? stop;
    private Thread? waiter;
    private int interval = 25;
    private long epoch, deadline;
    private bool enabled, dispatching, fallback, disposed;

    public FrameClock() => idle.Tick += (_, _) => Dispatch();

    public event EventHandler? Tick;
    public int ActiveRate { get; private set; }

    public bool Enabled
    {
        get => enabled;
        set
        {
            if (enabled == value || disposed) return;
            enabled = value;
            epoch = Stopwatch.GetTimestamp();
            Schedule();
        }
    }

    public void Start() => Enabled = true;
    public void Stop() => Enabled = false;

    // A millisecond interval selects the ordinary, low-power WinForms timer.
    public int Interval
    {
        get => ActiveRate == 0 ? interval : (int)Math.Round(1000d / ActiveRate);
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            if (ActiveRate == 0 && value == interval) return;
            ActiveRate = 0;
            interval = value;
            Schedule();
        }
    }

    public void SetActive(int refreshRate)
    {
        int rate = PointerDisplay.NormalizeRefreshRate(unchecked((uint)refreshRate));
        if (ActiveRate == rate) return;
        ActiveRate = rate;
        epoch = Stopwatch.GetTimestamp();
        Schedule();
    }

    // Derive each deadline from the start of the display mode, not the
    // last callback. Round up to the first clock tick of the next frame.
    internal static long NextDeadline(long start, long now, int rate)
    {
        long frequency = Stopwatch.Frequency;
        long slot = (now - start) * rate / frequency + 1;
        return start + (slot * frequency + rate - 1) / rate;
    }

    private void Schedule()
    {
        if (disposed || dispatching) return;
        if (enabled && ActiveRate != 0 && !fallback)
        {
            idle.Stop();
            if (alarm == null) StartWaiter();
            long now = Stopwatch.GetTimestamp();
            deadline = NextDeadline(epoch, now, ActiveRate);
            // Negative times are relative, in 100 ns units.
            long due = -(long)Math.Ceiling((deadline - now) * (double)TimeSpan.TicksPerSecond / Stopwatch.Frequency);
            if (!alarm!.SafeWaitHandle.IsInvalid &&
                SetWaitableTimer(alarm.SafeWaitHandle, in due, 0, 0, 0, false)) return;
            fallback = true;
        }
        if (deadline != 0 && waiter != null) CancelWaitableTimer(alarm!.SafeWaitHandle);
        deadline = 0;
        idle.Interval = Interval;
        idle.Enabled = enabled;
    }

    private void StartWaiter()
    {
        alarm = new Alarm();
        if (alarm.SafeWaitHandle.IsInvalid) return;
        CreateHandle(new CreateParams { Parent = -3 }); // HWND_MESSAGE
        nint target = Handle;
        stop = new(false);
        WaitHandle[] signals = [stop, alarm];
        waiter = new Thread(() =>
        {
            while (WaitHandle.WaitAny(signals) == 1)
            {
                // A full message queue may temporarily reject the post.
                while (!PostMessageW(target, FrameMessage, 0, 0))
                    if (stop.WaitOne(16)) return;
            }
        }) { IsBackground = true, Name = "Moss frame clock" };
        waiter.Start();
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg != FrameMessage)
        {
            base.WndProc(ref message);
            return;
        }
        // A message posted before a monitor switch, stop or hide can
        // still be waiting in the queue. Respect the current deadline.
        if (deadline == 0) return;
        if (Stopwatch.GetTimestamp() < deadline) Schedule();
        else Dispatch();
    }

    private void Dispatch()
    {
        if (!enabled || dispatching) return;
        dispatching = true;
        try { Tick?.Invoke(this, EventArgs.Empty); }
        finally
        {
            dispatching = false;
            Schedule();
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        enabled = false;
        idle.Dispose();
        stop?.Set();
        waiter?.Join();
        stop?.Dispose();
        alarm?.Dispose();
        if (Handle != 0) DestroyHandle();
    }

    private sealed class Alarm : WaitHandle
    {
        private const int HighResolution = 2, Synchronize = 0x100000, ModifyState = 2;
        public Alarm() => SafeWaitHandle = CreateWaitableTimerExW(0, 0, HighResolution, Synchronize | ModifyState);
    }

    [DllImport("kernel32.dll")]
    private static extern SafeWaitHandle CreateWaitableTimerExW(nint attributes, nint name, int flags, int access);
    [DllImport("kernel32.dll")]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, in long due, int period, nint callback, nint arg, bool resume);
    [DllImport("kernel32.dll")]
    private static extern bool CancelWaitableTimer(SafeWaitHandle timer);
    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint window, int message, nint wParam, nint lParam);
}
