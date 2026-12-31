using Moss.Windows;

public static class MediaEfficiencyChecks
{
    // Synthetic deadlines and probes only. No Windows sessions or devices.
    public static void Run()
    {
        var idle = new MediaSnapshot();
        var playing = new MediaSnapshot(true);
        var beat = playing with { Level = .4f };
        Require(MediaMonitor.PollDelay(100, 1350, 950, idle, false, false) == 960 &&
            MediaMonitor.PollDelay(100, 210, 950, idle, false, false) == 120,
            "An empty output should skip only ticks before the next transport or device scan");
        Require(MediaMonitor.PollDelay(200, 1350, 195, idle, false, false) == 1,
            "A slow device hid an overdue transport refresh");
        Require(MediaMonitor.PollDelay(100, 1350, null, idle, false, false) == 120 &&
            MediaMonitor.PollDelay(100, 1350, null, playing, true, true) == 54,
            "A pending transport response was delayed");
        Require(MediaMonitor.PollDelay(100, 0, 950, idle, false, false) == 120 &&
            MediaMonitor.PollDelay(100, 0, 560, playing, true, false) == 54,
            "An attached meter lost its sampling cadence");
        Require(MediaMonitor.PollDelay(100, 1350, 560, playing, true, false) == 486 &&
            MediaMonitor.PollDelay(100, 1350, 560, beat, true, false) == 54 &&
            MediaMonitor.PollDelay(100, 1350, 950, playing, false, false) == 54,
            "An empty output delayed decay or extended an audio-only hold");
        Require(MediaMonitor.PollDelay(100, 0, 560, beat, true, true) == 108 &&
            MediaMonitor.PollDelay(100, 0, 125, beat, true, true) == 54 &&
            MediaMonitor.PollDelay(100, 0, 950, beat, false, true) == 54,
            "Hidden beat metering interfered with transport or audio-only playback");
        CheckSpeech();
    }

    static void CheckSpeech()
    {
        using var reading = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        int opened = 0, closed = 0;
        bool cancelled = false;
        using var speech = new SpeechMonitor(() =>
        {
            int generation = Interlocked.Increment(ref opened);
            return new Probe(stop =>
            {
                if (generation > 1) return .5f;
                reading.Set();
                release.Wait(5000);
                cancelled = stop.IsCancellationRequested;
                return 1;
            }, () => Interlocked.Increment(ref closed));
        });
        speech.SetSuppressed(true);
        speech.SetEnabled(true);
        Require(opened == 0 && !speech.Speaking, "Started a hidden speech probe");
        speech.SetSuppressed(false);
        Require(reading.Wait(2000), "No speech probe on return");
        speech.SetSuppressed(true);
        speech.SetEnabled(true);
        speech.SetSuppressed(false);
        release.Set();
        Require(SpinWait.SpinUntil(() => speech.Level == .5f, 2000) && cancelled && opened == 2 && closed == 1,
            "A quick return retained a stale probe or lost fresh speech");
        speech.SetSuppressed(true);
        Require(!speech.Speaking && SpinWait.SpinUntil(() => Volatile.Read(ref closed) == 2, 2000),
            "A hidden pet retained a speech reading or device");
        speech.SetEnabled(false);
        speech.SetSuppressed(false);
        speech.Dispose();
        Require(opened == 2 && !speech.Speaking, "Returning overrode the microphone preference");
    }

    sealed class Probe(Func<CancellationToken, float?> read, Action close) : ISpeechProbe
    {
        public float? Read(long now, CancellationToken stop) => read(stop);
        public void Dispose() => close();
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
