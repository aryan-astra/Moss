using Moss.Core;

namespace Moss.Windows;

internal sealed class PetSounds : IDisposable
{
    private readonly object gate = new();
    private readonly SoundMixer mixer = new();
    private readonly SoundCooldown cooldown = new();
    private readonly Queue<SoundEvent> requests = new(12);
    private readonly AutoResetEvent wake = new(false);
    private readonly Func<AutoResetEvent, IEffectOutput> open;
    private readonly int idleMs;
    private Thread? worker;
    private int generation;
    private bool rendering, prepare, disposed;
    private int volume = 45;

    public PetSounds() : this(signal => new XAudioOutput(signal)) { }

    internal PetSounds(Func<AutoResetEvent, IEffectOutput> open, int idleMs = 12000)
    {
        this.open = open;
        this.idleMs = idleMs;
    }

    public int Volume
    {
        get { lock (gate) return volume; }
        set
        {
            lock (gate)
            {
                if (disposed) return;
                volume = Math.Clamp(value, 0, 100);
                if (volume == 0) Silence();
            }
        }
    }

    public void Play(Species pet, Act action, string? breed = null) => Queue(new(pet, action, breed));
    public void Play(Species pet, SoundCue cue, string? breed = null) => Queue(new(pet, cue, breed));

    public void Prepare()
    {
        lock (gate) if (!disposed && volume > 0) WakeOutput();
    }

    private void WakeOutput()
    {
        prepare = true;
        if (worker == null)
        {
            worker = new Thread(Pump) { IsBackground = true, Name = "Moss effects" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }
        wake.Set();
    }

    private void Queue(SoundEvent sound)
    {
        lock (gate)
        {
            if (disposed || volume == 0 || requests.Count >= 12 ||
                !cooldown.Accept(sound, Environment.TickCount64)) return;
            requests.Enqueue(sound);
            WakeOutput();
            if (rendering) return;
            rendering = true;
            _ = Task.Run(Render);
        }
    }

    // Keep synthesis ordered and off both the desktop and playback threads.
    private void Render()
    {
        while (true)
        {
            int ticket;
            SoundEvent sound;
            lock (gate)
            {
                if (!requests.TryDequeue(out sound))
                {
                    rendering = false;
                    return;
                }
                ticket = generation;
            }
            float[] samples;
            try { samples = SoundDesign.Render(sound, Random.Shared.Next()); }
            catch (Exception error) when (error is IOException or ArgumentException)
            {
                // A bad clip must not strand the rest of the render queue.
                continue;
            }
            lock (gate)
            {
                if (ticket != generation) continue;
                mixer.Add(samples);
                wake.Set();
            }
        }
    }

    private void Pump()
    {
        using (wake)
        {
            while (true)
            {
                bool requested;
                lock (gate)
                {
                    if (disposed) return;
                    requested = prepare || mixer.Active;
                }
                if (requested) PlaySession();
                else wake.WaitOne();
            }
        }
    }

    private void PlaySession()
    {
        Span<short> block = stackalloc short[IEffectOutput.Frames];
        bool staged = false, last = false;
        int ticket = 0;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                lock (gate)
                    if (disposed || (!prepare && !mixer.Active && (!staged || ticket != generation))) return;
                using var output = open(wake);
                long lastProgress = Environment.TickCount64;
                bool draining = false, sleeping = false;
                while (true)
                {
                    int pending = output.Pending;
                    bool warm;
                    lock (gate)
                    {
                        if (disposed) return;
                        warm = prepare;
                        prepare = false;
                    }
                    if ((warm || draining) && pending == 0)
                        lastProgress = Environment.TickCount64;
                    if (warm && sleeping)
                    {
                        output.Resume();
                        sleeping = false;
                    }
                    while (pending < IEffectOutput.Capacity)
                    {
                        lock (gate)
                        {
                            if (disposed) return;
                            if (!staged || ticket != generation)
                            {
                                staged = mixer.Read(block, volume);
                                if (!staged) break;
                                ticket = generation;
                                last = !mixer.Active;
                            }
                        }
                        if (sleeping) output.Resume();
                        sleeping = false;
                        output.Submit(block, last);
                        staged = false;
                        pending++;
                        lastProgress = Environment.TickCount64;
                    }

                    draining = pending > 0;
                    int elapsed = (int)Math.Min(int.MaxValue, Environment.TickCount64 - lastProgress);
                    if (draining)
                    {
                        // A driver that loses its endpoint may never report BufferEnd.
                        if (elapsed >= 500) throw new IOException("Audio queue stalled.");
                        wake.WaitOne(500 - elapsed);
                    }
                    else
                    {
                        if (elapsed >= idleMs) return;
                        if (!sleeping && elapsed >= 1200)
                        {
                            output.Suspend();
                            sleeping = true;
                        }
                        wake.WaitOne((sleeping ? idleMs : Math.Min(1200, idleMs)) - elapsed);
                    }
                }
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // Reopen the default endpoint once, retaining an unsubmitted block.
                // A later gesture can always start a new session after a disconnect.
                lock (gate)
                {
                    if (disposed) return;
                    if (attempt != 0)
                    {
                        Silence();
                        mixer.Clear();
                        return;
                    }
                }
                Thread.Sleep(60);
            }
        }
    }

    private void Silence()
    {
        generation++;
        prepare = false;
        requests.Clear();
        cooldown.Clear();
        mixer.FadeOut();
        wake.Set();
    }

    public void Stop()
    {
        lock (gate) if (!disposed) Silence();
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            Silence();
            mixer.Clear();
            if (worker == null) wake.Dispose();
        }
        worker?.Join(1000);
    }
}

// The simulation and the animal can report the same contact in one frame.
// Canonicalize those contacts before applying cooldowns.
internal readonly record struct SoundEvent(Species Pet, Act? Action, SoundCue? Cue, string? Breed)
{
    public SoundEvent(Species pet, SoundCue cue, string? breed = null) : this(pet, null, cue, breed) { }
    public SoundEvent(Species pet, Act action, string? breed = null) : this(pet, action, action switch
    {
        Act.Jump => SoundCue.Jump,
        Act.Land => SoundCue.Land,
        Act.Kick => SoundCue.Kick,
        Act.Drag => SoundCue.Drag,
        _ => null
    }, breed) { }
}

internal sealed class SoundCooldown
{
    private readonly Dictionary<(Act?, SoundCue?), long> next = [];

    public void Clear() => next.Clear();

    public bool Accept(SoundEvent sound, long now)
    {
        var key = sound.Cue.HasValue ? (null, sound.Cue) : sound.Action switch
        {
            Act.Walk or Act.Run or Act.Bound => ((Act?)null, (SoundCue?)SoundCue.Step),
            Act.Left or Act.Right or Act.Both => ((Act?)Act.Left, null),
            _ => (sound.Action, null)
        };
        if (next.TryGetValue(key, out long due) && now < due) return false;
        int gap = sound.Cue switch
        {
            SoundCue.Bounce or SoundCue.Pop or SoundCue.Wood => 110,
            SoundCue.Step => 260,
            SoundCue.Drag or SoundCue.Flutter or SoundCue.YarnRoll => 420,
            SoundCue.Rub => 315,
            SoundCue.Enter or SoundCue.Exit => 550,
            SoundCue.BubbleBlow => 330,
            SoundCue.Goal or SoundCue.Complete => 750,
            null => sound.Action switch
            {
                Act.Idle or Act.Busy => 18000,
                Act.Lie or Act.Sleep or Act.Sit => 2800,
                Act.Walk or Act.Run or Act.Bound => 650,
                Act.Left or Act.Right or Act.Both => 95,
                Act.Pat => sound.Pet is Species.Cat or Species.BlackCat ? 480 : 265,
                Act.Dizzy => 1150,
                Act.Purr => 1150,
                Act.Speak => sound.Pet is Species.Cat or Species.BlackCat ? 900 : 480,
                _ => 340
            },
            _ => 145
        };
        next[key] = now + gap;
        return true;
    }
}
