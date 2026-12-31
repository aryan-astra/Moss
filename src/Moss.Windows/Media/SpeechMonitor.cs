namespace Moss.Windows;

// Peak envelopes can approximate speech, but can't distinguish voices from
// every other sound. Require nearby, varying peaks to reject a key tap or hum.
internal sealed class SpeechActivity
{
    float floor, previous, level;
    long last, until;

    public float Update(float peak, long now)
    {
        if (now - last is < 0 or > 180)
        {
            floor = previous = level = 0;
            until = 0;
        }
        last = now;
        // Follow quiet gaps quickly. Only raise the noise floor between
        // phrases, so a long sentence doesn't become its own background.
        if (peak < floor) floor += (peak - floor) * .3f;
        else if (now >= until) floor += (peak - floor) * .008f;
        float threshold = Math.Max(.017f, 2.5f * floor);
        if (peak >= threshold && previous >= threshold &&
            Math.Abs(peak - previous) >= .17f * Math.Max(peak, previous))
            until = now + 180;
        previous = peak;
        if (now >= until) return level = 0;
        float target = Math.Min(1, MathF.Sqrt(Math.Max(0, peak - floor) * 4));
        return level = Math.Max(target, level * .68f);
    }
}

internal interface ISpeechProbe : IDisposable
{
    // null means there is no confirmed active, unmuted input.
    float? Read(long now, CancellationToken stop);
}

internal sealed class SpeechMonitor : IDisposable
{
    readonly object gate = new();
    readonly Func<ISpeechProbe> create;
    CancellationTokenSource? run;
    bool enabled, suppressed, started, disposed;
    float level;
    long sampledAt;

    public SpeechMonitor(Func<ISpeechProbe>? create = null) => this.create = create ?? (() => new SpeechPeaks());

    public float Level
    {
        get
        {
            lock (gate) return Environment.TickCount64 - sampledAt < 220 ? level : 0;
        }
    }

    public bool Speaking => Level > 0;

    public void SetEnabled(bool value)
    {
        lock (gate)
        {
            enabled = value;
            UpdateWorker();
        }
    }

    // Only a visible pet consumes microphone levels. Cancel the probe just
    // like a pause, without overriding the user's preference on return.
    public void SetSuppressed(bool value)
    {
        lock (gate)
        {
            suppressed = value;
            UpdateWorker();
        }
    }

    void UpdateWorker()
    {
        bool needed = enabled && !suppressed;
        if (disposed || needed == (run != null)) return;
        if (!needed)
        {
            Stop();
            return;
        }
        run = new();
        if (started) return;
        var thread = new Thread(Watch) { IsBackground = true, Name = "Moss speech" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        started = true;
    }

    // Keep all COM calls on one worker, including release. A slow device
    // can't block pause/exit or submit an old result after a quick restart.
    void Watch()
    {
        while (true)
        {
            CancellationToken stop;
            lock (gate)
            {
                if (run == null)
                {
                    started = false;
                    return;
                }
                stop = run.Token;
            }
            try
            {
                using var probe = create();
                while (!stop.IsCancellationRequested)
                {
                    long now = Environment.TickCount64;
                    float? reading = probe.Read(now, stop);
                    lock (gate)
                    {
                        if (stop.IsCancellationRequested) break;
                        sampledAt = now;
                        level = reading is > 0 and <= 1 ? reading.Value : 0;
                        Monitor.Wait(gate, reading.HasValue ? 45 : 800);
                    }
                }
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // Device invalidated, audio service stopped, or access denied.
                lock (gate)
                {
                    if (stop.IsCancellationRequested) continue;
                    level = 0;
                    Monitor.Wait(gate, 2500);
                }
            }
        }
    }

    void Stop()
    {
        level = 0;
        run?.Cancel();
        run?.Dispose();
        run = null;
        Monitor.Pulse(gate);
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            Stop();
        }
    }
}
