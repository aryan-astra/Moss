using Moss.Windows;
using System.Runtime.InteropServices;

public static class EditFocusChecks
{
    public static void Run()
    {
        Metadata();
        HostedFocus();
        Pulses();
        Polling();
        Callback();
        StalledProvider();
    }

    static void HostedFocus()
    {
        int moss = Environment.ProcessId, host = moss + 1, child = moss + 2;
        Require(EditWindow.Match(11, 12, host, host, false) == new EditWindow(11, 12, host), "native field");
        Require(EditWindow.Match(11, 12, host, child, true) == new EditWindow(11, 12, child), "hosted field");
        Require(EditWindow.Match(11, 12, host, child, false) == default, "unrelated process");
        Require(EditWindow.Match(11, 12, host, moss, true) == default &&
            EditWindow.Match(11, 12, moss, child, true) == default &&
            EditWindow.Match(11, 12, host, 0, true) == default, "own or unknown process");
    }

    static void Polling()
    {
        Require(!EditMonitor.ShouldPoll(false, false, 1000, 0, 0), "unprompted discovery");
        Require(EditMonitor.ShouldPoll(false, true, 1000, 1000, 0), "first input did not start discovery");
        Require(!EditMonitor.ShouldPoll(false, true, 1359, 1359, 1000), "rapid unconfirmed queries");
        Require(!EditMonitor.ShouldPoll(true, true, 1039, 1039, 1000), "unbounded activity queries");
        Require(EditMonitor.ShouldPoll(true, false, 1040, 1010, 1000), "delayed notification after input");
        Require(!EditMonitor.ShouldPoll(true, false, 1250, 1100, 1200), "fast polling continued after activity");
        Require(EditMonitor.ShouldPoll(true, false, 1300, 1100, 1200), "idle focus no longer revalidated");
    }

    static void Metadata()
    {
        Dictionary<EditProperty, object?> fields = new()
        {
            [EditProperty.Process] = 41, [EditProperty.ControlType] = 50004,
            [EditProperty.Password] = false, [EditProperty.ReadOnly] = false,
            [EditProperty.Focused] = true, [EditProperty.Enabled] = true,
            [EditProperty.Offscreen] = false, [EditProperty.HasTextPattern] = true,
            [EditProperty.Bounds] = new double[] { -1910.5, 804, 312, 52 }
        };
        var client = new Rectangle(-1920, 100, 1200, 900);
        // Unsupported booleans default to false when ignoreDefault is false.
        object? Read(EditProperty property, bool ignoreDefault) =>
            fields[property] ?? (ignoreDefault ? null : false);
        bool Accepted() => EditAutomation.Eligible(Read, 41, client, out _);
        Require(EditAutomation.Eligible(Read, 41, client, out var bounds)
            && bounds == new Rectangle(-1911, 804, 313, 52), "mixed-display edit bounds");
        foreach (var (key, original) in fields.ToArray())
        {
            fields[key] = null;
            Require(Accepted() == (key == EditProperty.Offscreen), $"missing {key}");
            if (original is bool flag)
            {
                fields[key] = !flag;
                Require(!Accepted(), $"unsafe {key}");
            }
            fields[key] = original;
        }
        fields[EditProperty.ControlType] = 50003;
        Require(Accepted(), "editable search combo");
        fields[EditProperty.HasTextPattern] = false;
        Require(!Accepted(), "selection-only combo");
        fields[EditProperty.HasTextPattern] = true;
        fields[EditProperty.ControlType] = 50030;
        fields[EditProperty.Offscreen] = null;
        Require(Accepted(), "visible RichEdit without IsOffscreen");
        Require(!EditAutomation.Eligible(Read, 41, Rectangle.Empty, out _) &&
            !EditAutomation.Eligible(Read, 41, new Rectangle(0, 0, 1000, 900), out _),
            "unverified foreground geometry");
        Require(!EditAutomation.Eligible(Read, 42, client, out _), "different process");
        fields[EditProperty.Bounds] = new double[] { double.NaN, 0, 120, 20 };
        Require(!Accepted(), "malformed geometry");
        fields[EditProperty.Bounds] = new double[] { -1800, 100, 120, 20 };
        fields[EditProperty.ControlType] = 50000;
        Require(!Accepted(), "non-editor");
    }

    static void Pulses()
    {
        Require(!DesktopInput.MouseActivity(0, 0, 0, 0, 0) && !DesktopInput.MouseActivity(8, 0, 0, 0, 0),
            "empty relative mouse packet interrupted typing");
        Require(DesktopInput.MouseActivity(1, 0, 0, 0, 0) && DesktopInput.MouseActivity(0, 0, 0, -1, 0) &&
            DesktopInput.MouseActivity(0, 0, 0, 0, 1) && DesktopInput.MouseActivity(0, 1, 0, 0, 0) &&
            DesktopInput.MouseActivity(0, 0x400, 0, 0, 0) && DesktopInput.MouseActivity(0, 0, 1, 0, 0),
            "pointer, button or wheel activity mistaken for typing");
        Require(DesktopInput.Fresh(uint.MaxValue - 10, 5, (1L << 32) + 20), "wrapped session timer");
        Require(!DesktopInput.Fresh(800, 795, 820) && !DesktopInput.Fresh(700, 710, 1000),
            "reordered or delayed session input");
        var activity = new EditActivity();
        var editor = new EditWindow(11, 12, 41);
        var bounds = new Rectangle(-900, 300, 400, 200);
        var caret = new Rectangle(-640, 340, 1, 20);
        EditFocus Sample(long now, long change, bool input = false, bool mouse = false, long token = 1,
            long lag = 0) => activity.Update(now, input, mouse, editor, caret,
                new(token, bounds, change), now - lag);
        var start = Sample(1000, 0, true);
        Require(start.Confirmed && start.Anchor == caret && start.Serial == 0 && !start.Recent, "shortcut only");
        Require(Sample(1450, 1400).Serial == 0, "programmatic update");
        Require(Sample(1470, 1400, true).Serial == 1, "change before activity");
        Require(Sample(1500, 1400, true).Serial == 1, "one change consumed twice");
        Require(Sample(1560, 1550).Serial == 2, "activity before change");
        Require(Sample(1580, 1570).Serial == 2, "one input consumed twice");
        Require(!Sample(1600, 1590, true, true).Recent, "mouse interrupts activity");
        Require(Sample(1690, 1590, true).Serial == 2, "late mouse edit");
        caret = new(10, 10, 2, 22);
        var other = Sample(1740, 0, token: 2);
        Require(other.Epoch != start.Epoch && !other.Recent && other.Anchor == bounds, "same-HWND switch");
        Require(Sample(1900, 1880, true, token: 2).Recent, "fresh update");
        Require(!Sample(2750, 1880, token: 2).Recent, "quiet timeout");
        Require(!Sample(2800, 2770, true, token: 2, lag: 351).Confirmed, "stale provider");
        Require(!Sample(2810, 2800, true, token: 0).Confirmed, "unknown focus");
        activity.Reset();
        Require(!Sample(2900, 2880).Recent, "reset consumed old input");
    }

    static void Callback()
    {
        // Exercise COM visibility without connecting to a desktop or control.
        var sink = new EditAutomation.Signal();
        nint handle = Marshal.GetComInterfaceForObject(sink, typeof(IEditChanged));
        try
        {
            sink.HandleAutomationEvent(0, 20014);
            Require(sink.Latest == 0, "selection is not a change");
            sink.HandleAutomationEvent(0, 20015);
            Require(sink.Latest != 0, "content-change notification");
        }
        finally { Marshal.Release(handle); }
    }

    static void StalledProvider()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var ended = new ManualResetEventSlim();
        var probe = new PausedProbe(entered, release, ended);
        using var monitor = new EditMonitor(() => probe);
        var window = new EditWindow(1, 2, 3);
        try
        {
            long now = Environment.TickCount64;
            Require(!monitor.Update(now, true, false, window, default).Confirmed, "unconfirmed startup");
            Require(entered.Wait(5000) && probe.Mta, "metadata must run on a background MTA");
            for (int i = 1; i <= 50; i++)
                Require(!monitor.Update(now + i * 400, true, false, window, default).Confirmed, "stalled query");
            monitor.Reset();
            monitor.Dispose();
            Require(!ended.IsSet && probe.Reads == 1, "poll or shutdown waited for the provider");
        }
        finally { release.Set(); }
        Require(ended.Wait(5000) && probe.Reads == 1, "queued requests survived disposal");
    }

    sealed class PausedProbe(ManualResetEventSlim entered, ManualResetEventSlim release,
        ManualResetEventSlim ended) : IEditProbe
    {
        public bool Mta;
        public int Reads;
        public EditReport Read(EditWindow target)
        {
            Reads++;
            Mta = Thread.CurrentThread.GetApartmentState() == ApartmentState.MTA && Thread.CurrentThread.IsBackground;
            entered.Set();
            release.Wait(10000);
            return new(1, new Rectangle(10, 10, 20, 40), Environment.TickCount64);
        }
        public void Reset() { }
        public void Dispose() => ended.Set();
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception($"Edit focus: {message}");
    }
}
