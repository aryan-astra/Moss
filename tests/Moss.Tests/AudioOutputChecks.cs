using System.Diagnostics;
using Moss.Core;
using Moss.Windows;

internal static class AudioOutputChecks
{
    public static void Run()
    {
        var sink = new Probe();
        using (var sounds = new PetSounds(sink.Open, idleMs: 350))
        {
            sounds.Volume = 0;
            sounds.Prepare();
            sounds.Play(Species.Cat, Act.Speak);
            if (sink.Opens != 0) throw new Exception("Opened a muted audio device");
            sounds.Volume = 45;
            sounds.Play(Species.BlackCat, Act.Purr);
            Wait(() => sink.Ends == 1, "Missing end of purr");
            if (sink.Blocks < 100 || !sink.Audible) throw new Exception("Truncated or silent purr");
            sounds.Play(Species.Cat, SoundCue.Step);
            Wait(() => sink.Ends == 2, "Lost the next step");
            if (sink.Opens != 1) throw new Exception("Reopened between effects");
            Wait(() => sink.Closes == 1, "Did not release an idle voice");
            sounds.Play(Species.Octopus, SoundCue.Pop);
            Wait(() => sink.Ends == 3, "No playback after idle");
        }
        if (sink.Closes != 2) throw new Exception("Leaked an idle output");

        sink = new Probe { FailOpens = 1 };
        using (var sounds = new PetSounds(sink.Open))
        {
            sounds.Play(Species.Cat, Act.Speak);
            Wait(() => sink.Ends == 1, "No retry after a failed open");
            if (sink.Opens != 2) throw new Exception("Unbounded device retry");
        }
        sink = new Probe { FailSubmits = 1 };
        using (var sounds = new PetSounds(sink.Open))
        {
            sounds.Play(Species.Dog, SoundCue.Jump);
            Wait(() => sink.Ends == 1, "Lost the cue during a device switch");
            if (sink.Opens != 2 || !sink.Audible) throw new Exception("Device switch lost samples");
        }
        sink = new Probe { FailOpens = 2 };
        using (var sounds = new PetSounds(sink.Open))
        {
            sounds.Play(Species.Cat, SoundCue.Step);
            Wait(() => sink.Opens == 2, "Missing second attempt");
            Thread.Sleep(100);
            sounds.Play(Species.Cat, SoundCue.Land);
            Wait(() => sink.Ends == 1, "New cue suppressed after two failures");
        }
        sink = new Probe { StallFirst = true };
        using (var sounds = new PetSounds(sink.Open))
        {
            sounds.Play(Species.BlackCat, Act.Purr);
            Wait(() => sink.Ends == 1, "No recovery when audio callbacks stop");
            if (sink.Opens != 2) throw new Exception("Expected one replacement for stalled output");
        }
        using var slow = new ManualResetEventSlim();
        sink = new Probe();
        using (var sounds = new PetSounds(signal =>
        {
            var opened = sink.Open(signal);
            slow.Wait(2000);
            return opened;
        }, idleMs: 80))
        {
            sounds.Play(Species.Dog, Act.Speak);
            Wait(() => sink.Opens == 1, "Output did not start");
            sounds.Volume = 0;
            slow.Set();
            Wait(() => sink.Closes == 1, "Muted device retained");
            if (sink.Blocks != 0) throw new Exception("Played a stale attack after mute");
        }
    }

    private static void Wait(Func<bool> ready, string error)
    {
        if (!SpinWait.SpinUntil(ready, 4000)) throw new Exception(error);
    }

    private sealed class Probe : IEffectOutput
    {
        public int FailOpens, FailSubmits;
        public bool StallFirst;
        public volatile int Opens, Closes, Ends, Blocks;
        public volatile bool Audible;
        private AutoResetEvent wake = null!;
        public IEffectOutput Open(AutoResetEvent signal)
        {
            wake = signal;
            Opens++;
            if (FailOpens-- > 0) throw new IOException();
            return this;
        }
        public int Pending => StallFirst && Opens == 1 && Blocks > 0 ? IEffectOutput.Capacity : 0;
        public void Suspend() { }
        public void Resume() { }
        public void Dispose() => Closes++;
        public void Submit(ReadOnlySpan<short> samples, bool last)
        {
            if (FailSubmits-- > 0) throw new IOException();
            Blocks++;
            foreach (var sample in samples) if (sample != 0) Audible = true;
            if (last) Ends++;
            wake.Set();
        }
    }

    // The media worker can win the startup race while Studio is being painted.
    // Keep both monitors alive concurrently and then release one at a time.
    public static void EndpointMonitors()
    {
        for (int i = 0; i < 12; i++)
        {
            bool volumeFirst = i % 2 == 1;
            using var volume = new OutputVolume();
            if (volumeFirst) Baseline(volume);
            using var ready = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            var worker = Task.Run(() =>
            {
                using var peaks = new AudioPeaks();
                peaks.Read(0);
                ready.Set();
                if (!peaks.Available) throw new Exception("Media endpoint did not open");
                if (!release.Wait(10000)) throw new Exception("Audio monitor handshake timed out");
                peaks.Read(4000);
                if (!peaks.Available) throw new Exception("Media endpoint lost on refresh");
            });
            try
            {
                if (!ready.Wait(10000)) throw new Exception("Media endpoint did not open");
                if (!volumeFirst) Baseline(volume);
                // Alternate ordered shutdown with overlapping device refreshes.
                if (i % 4 >= 2) release.Set();
                volume.Changed(4000);
                if (!volume.Available) throw new Exception("Volume endpoint lost on refresh");
                if (volumeFirst) volume.Dispose();
            }
            finally
            {
                release.Set();
                worker.GetAwaiter().GetResult();
            }
            if (!volumeFirst)
            {
                volume.Changed(8000);
                if (!volume.Available) throw new Exception("Media shutdown invalidated the volume endpoint");
            }
        }
        Console.WriteLine("12 simultaneous volume and media endpoint cycles passed in both startup orders.");

        static void Baseline(OutputVolume volume)
        {
            if (volume.Changed(0)) throw new Exception("Opening the endpoint raised a volume gesture");
            if (!volume.Available) throw new Exception("Volume endpoint did not open");
        }
    }

    // Opt in on a Windows machine with an output endpoint. Do not play
    // audible samples, record the user's audio, or change system settings.
    public static void Device()
    {
        using var process = Process.GetCurrentProcess();
        using var wake = new AutoResetEvent(false);
        var silence = new short[IEffectOutput.Frames];
        void Cycle()
        {
            using var output = new XAudioOutput(wake);
            void WaitForSpace(int limit)
            {
                while (output.Pending >= limit)
                    if (!wake.WaitOne(1000)) throw new Exception("Missing buffer completion callback");
            }
            for (int burst = 0; burst < 2; burst++)
            {
                for (int i = 0; i < 10; i++)
                {
                    WaitForSpace(IEffectOutput.Capacity);
                    output.Submit(silence, i == 9);
                }
                WaitForSpace(1);
                output.Suspend();
                output.Resume();
            }
            output.Submit(silence, true); // dispose while the last buffer is queued
        }
        for (int i = 0; i < 3; i++) Cycle();
        long before = GC.GetTotalMemory(true);
        process.Refresh();
        int handles = process.HandleCount;
        for (int i = 0; i < 20; i++) Cycle();
        long after = GC.GetTotalMemory(true);
        process.Refresh();
        Console.WriteLine($"20 XAudio2 device cycles passed. Handles {handles} -> {process.HandleCount}. Managed bytes {before} -> {after}.");
        if (process.HandleCount > handles + 10) throw new Exception("Check audio device handle growth");
    }
}
