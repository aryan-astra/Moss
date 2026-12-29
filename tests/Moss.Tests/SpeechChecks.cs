using Moss.Windows;
using static Moss.Windows.AudioPeaks;
using EndpointVolume = Moss.Windows.OutputVolume.IAudioEndpointVolume;

public static class SpeechChecks
{
    // Only synthetic numeric readings. Never enumerate hardware or start audio.
    public static void Run()
    {
        var activity = new SpeechActivity();
        for (int i = 0; i < 100; i++)
            Require(activity.Update(i % 7 == 0 ? .8f : .004f, i * 45) == 0, "Reacted to a single tap");
        activity = new();
        for (int i = 0; i < 100; i++)
            Require(activity.Update(.06f + .002f * (i % 2), i * 45) == 0, "Reacted to a steady hum");

        activity = new();
        Require(activity.Update(.04f, 0) == 0, "A single peak started speech");
        float loud = activity.Update(.24f, 45);
        float soft = activity.Update(.05f, 90);
        Require(loud is > 0 and <= 1 && soft > 0 && soft < loud, "Lost speech dynamics");
        Require(activity.Update(0, 135) > 0 && activity.Update(0, 240) > 0 && activity.Update(0, 285) == 0,
            "Did not bridge a short gap or settle after speech");
        Require(activity.Update(.24f, 330) == 0 && activity.Update(.05f, 375) > 0 &&
            activity.Update(.18f, 900) == 0, "Carried speech across a stale observation");
        for (int i = 1; i <= 200; i++)
            Require(activity.Update(i % 2 == 1 ? .05f : .2f, 900 + 45 * i) > 0,
                "The noise floor swallowed sustained speech");
        CheckInput();
        CheckWorker();
    }

    static void CheckInput()
    {
        var source = new Meter();
        var input = new SpeechPeaks.Input(source, source, source);
        Require(input.Read(0, default) == 0, "Immediate speech on acquisition");
        source.Peak = .35f;
        Require(input.Read(45, default) > 0, "Ignored an active unmuted microphone");
        input.Present = false;
        Require(input.Read(90, default) == null, "Retained a removed microphone");
        input.Present = true;
        source.State = 0;
        Require(input.Read(90, default) == null, "Retained an inactive session");
        source.State = 2;
        Require(input.Read(90, default) == null, "Retained an expired session");
        source.State = 1;
        source.SessionMuted = 1;
        Require(input.Read(90, default) == null, "Ignored session mute");
        source.SessionMuted = 0;
        source.DeviceMuted = 1;
        Require(input.Read(90, default) == null, "Ignored device mute");
        source.DeviceMuted = 0;
        source.Volume = 0;
        Require(input.Read(90, default) == null, "Ignored zero volume");
        source.Volume = float.NaN;
        Require(input.Read(90, default) == null, "Accepted an unknown volume");
        source.Volume = 1;
        Require(input.Read(90, new CancellationToken(true)) == null && source.Reads == 2,
            "Read a peak after stop, mute, or loss of the session");
        foreach (float invalid in new[] { -1f, 1.01f, float.PositiveInfinity, float.NaN })
        {
            source.Peak = invalid;
            Require(input.Read(90, default) == null, "Accepted an invalid peak");
        }
    }

    static void CheckWorker()
    {
        using var blocked = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        int created = 0, closed = 0;
        bool stall = false;
        using var monitor = new SpeechMonitor(() =>
        {
            int generation = Interlocked.Increment(ref created);
            return new Probe(() =>
            {
                if (generation > 1) return null;
                if (!Volatile.Read(ref stall)) return .8f;
                blocked.Set();
                release.Wait(3000);
                return 1;
            }, () => Interlocked.Increment(ref closed));
        });
        Require(created == 0 && !monitor.Speaking, "Probed before enable");
        monitor.SetEnabled(true);
        monitor.SetEnabled(true);
        Require(SpinWait.SpinUntil(() => monitor.Speaking, 2000), "No worker reading");
        Volatile.Write(ref stall, true);
        Require(blocked.Wait(2000) && SpinWait.SpinUntil(() => !monitor.Speaking, 1000),
            "A stalled device left speech active");
        monitor.SetEnabled(false);
        monitor.SetEnabled(true);
        release.Set();
        Require(SpinWait.SpinUntil(() => Volatile.Read(ref created) == 2, 2000) &&
            closed == 1 && !monitor.Speaking, "Replayed a previous worker's reading");
        monitor.Dispose();
        monitor.SetEnabled(true);
        Require(SpinWait.SpinUntil(() => Volatile.Read(ref closed) == 2, 2000) &&
            created == 2 && !monitor.Speaking, "Leaked a probe or restarted after shutdown");
    }

    sealed class Probe(Func<float?> read, Action close) : ISpeechProbe
    {
        public float? Read(long now, CancellationToken stop) => read();
        public void Dispose() => close();
    }

    sealed class Meter : ISession, IVolume, EndpointVolume, IMeter
    {
        public int State = 1, SessionMuted, DeviceMuted, Reads;
        public float Peak = .08f, Volume = 1;
        public void GetState(out int state) => state = State;
        void IVolume.GetMute(out int muted) => muted = SessionMuted;
        public void GetMute(out int muted) => muted = DeviceMuted;
        public void GetMasterVolume(out float value) => value = Volume;
        public void GetMasterVolumeLevelScalar(out float level) => level = Volume;
        public void GetPeakValue(out float peak) { Reads++; peak = Peak; }
        public void RegisterControlChangeNotify() => throw new NotSupportedException();
        public void UnregisterControlChangeNotify() => throw new NotSupportedException();
        public void GetChannelCount() => throw new NotSupportedException();
        public void SetMasterVolume() => throw new NotSupportedException();
        public void SetMasterVolumeLevel() => throw new NotSupportedException();
        public void SetMasterVolumeLevelScalar() => throw new NotSupportedException();
        public void GetMasterVolumeLevel() => throw new NotSupportedException();
        public void SetChannelVolumeLevel() => throw new NotSupportedException();
        public void SetChannelVolumeLevelScalar() => throw new NotSupportedException();
        public void GetChannelVolumeLevel() => throw new NotSupportedException();
        public void GetChannelVolumeLevelScalar() => throw new NotSupportedException();
        public void SetMute() => throw new NotSupportedException();
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
