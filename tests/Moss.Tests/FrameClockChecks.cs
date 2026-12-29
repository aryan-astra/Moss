using System.Diagnostics;
using Moss.Windows;

internal static class FrameClockChecks
{
    public static void Run()
    {
        foreach (uint invalid in new[] { 0u, 1u, 1001u, uint.MaxValue })
            Check(PointerDisplay.NormalizeRefreshRate(invalid) == 60, "Invalid monitor mode did not fall back to 60 Hz");

        long frequency = Stopwatch.Frequency;
        long start = 123 * frequency + 79;
        foreach (int rate in new[] { 24, 59, 60, 75, 90, 120, 144, 165, 240, 360, 500, 1000 })
        {
            Check(PointerDisplay.NormalizeRefreshRate((uint)rate) == rate, $"Changed a valid {rate} Hz display mode");
            long due = start;
            for (int frame = 1; frame <= rate * 3; frame++)
            {
                due = FrameClock.NextDeadline(start, due, rate);
                long error = (due - start) * rate - frame * frequency;
                Check(error >= 0 && error < rate, $"Frame pacing drifted at {rate} Hz");
            }
            // A stalled UI must skip whole frames without shifting phase.
            long late = start + 7 * frequency + frequency / (2 * rate);
            Check(FrameClock.NextDeadline(start, late, rate) == 7 * frequency + FrameClock.NextDeadline(start, start, rate),
                $"A late callback queued catch-up work at {rate} Hz");
        }
        if (Environment.UserInteractive) CheckDispatch();
    }

    // Pump only a message-only window. No visible forms or pointer changes.
    private static void CheckDispatch()
    {
        using var timer = new FrameClock();
        var owner = Thread.CurrentThread;
        int count = 0;
        bool nested = false, wrongThread = false;
        timer.Tick += (_, _) =>
        {
            if (Thread.CurrentThread != owner) wrongThread = true;
            switch (++count)
            {
                case 1:
                    Thread.Sleep(30);
                    Application.DoEvents();
                    nested = count != 1;
                    timer.SetActive(144);
                    break;
                case 2:
                    timer.Interval = 40;
                    break;
                case 3:
                    timer.Stop();
                    break;
            }
        };
        timer.SetActive(240);
        timer.Start();
        Thread.Sleep(30);
        timer.Stop();
        Application.DoEvents();
        Check(count == 0, "A queued wake-up survived Stop");
        timer.Start();
        var timeout = Stopwatch.StartNew();
        while (timer.Enabled && timeout.ElapsedMilliseconds < 5000)
        {
            Application.DoEvents();
            Thread.Sleep(1);
        }
        Check(count == 3 && !timer.Enabled && !nested && !wrongThread && timer.ActiveRate == 0,
            "UI delivery, rate switching or timer shutdown failed");
        timer.SetActive(240);
        timer.Start();
        Thread.Sleep(30);
        timer.Dispose();
        Application.DoEvents();
        Check(count == 3 && !timer.Enabled, "A pending frame survived disposal");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
