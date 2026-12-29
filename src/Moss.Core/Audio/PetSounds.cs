namespace Moss.Core;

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
    private bool rendering, prepare, releaseAfterDrain, disposed;
    private int volume = 45;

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
    public void PlayLamp(Species pet, SoundCue cue, float speed) =>
        Queue(new SoundEvent(pet, cue) { ReelSpeed = speed });

    public void Prepare()
    {
        lock (gate) if (!disposed && volume > 0) WakeOutput();
    }

    private void WakeOutput()
    {
        releaseAfterDrain = false;
        prepare = true;
        if (worker == null)
        {
            worker = new Thread(Pump) { IsBackground = true, Name = "Moss effects" };
            if (OperatingSystem.IsWindows()) worker.SetApartmentState(ApartmentState.MTA);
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
        // Retain the small in-flight FIFO until the endpoint reports consumption.
        // A disconnect can otherwise swallow the entire attack of a short cue
        // even though every Submit succeeded. Never replay an acknowledged block.
        const int capacity = IEffectOutput.Capacity, frames = IEffectOutput.Frames;
        Span<short> samples = stackalloc short[capacity * frames];
        Span<(int Generation, bool Last)> packets = stackalloc (int, bool)[capacity];
        int first = 0, retained = 0;
        int operationGeneration = 0;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                lock (gate)
                {
                    if (disposed || releaseAfterDrain)
                    {
                        // Never reconnect a device just to play a cancelled fade.
                        mixer.Clear();
                        return;
                    }
                    while (retained > 0 && packets[first].Generation != generation)
                    {
                        first = (first + 1) % capacity;
                        retained--;
                    }
                    if (!prepare && !mixer.Active && retained == 0) return;
                    if (operationGeneration != generation) attempt = 0;
                    operationGeneration = generation;
                }
                using var output = open(wake);
                long lastProgress = Environment.TickCount64;
                bool sleeping = false;
                int submitted = 0;
                while (true)
                {
                    int pending = output.Pending;
                    int completed = submitted - pending;
                    if (completed > 0)
                    {
                        lastProgress = Environment.TickCount64;
                        for (int i = 0; i < completed; i++)
                        {
                            if (packets[first].Last) attempt = 0;
                            first = (first + 1) % capacity;
                            retained--;
                        }
                    }
                    bool warm;
                    lock (gate)
                    {
                        if (disposed) return;
                        if (releaseAfterDrain && pending == 0)
                        {
                            // A device opened during Stop has no audible tail.
                            if (submitted == 0) mixer.Clear();
                            if (!mixer.Active) return;
                        }
                        // A successful silent warm-up has no final packet to
                        // acknowledge. The next real gesture gets its own retry.
                        if (retained == 0 && pending == 0 && !mixer.Active && !rendering && requests.Count == 0)
                            attempt = 0;
                        warm = prepare;
                        prepare = false;
                    }
                    if (warm && pending == 0)
                        lastProgress = Environment.TickCount64;
                    if (warm && sleeping)
                    {
                        output.Resume();
                        sleeping = false;
                    }
                    while (pending < capacity)
                    {
                        int slot = (first + pending) % capacity;
                        Span<short> block = samples.Slice(slot * frames, frames);
                        lock (gate)
                        {
                            if (disposed) return;
                            if (operationGeneration != generation)
                            {
                                attempt = 0;
                                operationGeneration = generation;
                            }
                            if (submitted == 0 && pending == 0) mixer.DiscardFades();
                            // Stop may have arrived while opening the replacement.
                            if (pending < retained && packets[slot].Generation != generation)
                                retained = pending;
                            if (pending == retained)
                            {
                                if (!mixer.Read(block, volume)) break;
                                packets[slot] = (generation, !mixer.Active);
                                retained++;
                            }
                        }
                        if (sleeping) output.Resume();
                        sleeping = false;
                        output.Submit(block, packets[slot].Last);
                        pending++;
                        lastProgress = Environment.TickCount64;
                    }

                    submitted = pending;
                    int elapsed = (int)Math.Min(int.MaxValue, Environment.TickCount64 - lastProgress);
                    if (pending > 0)
                    {
                        // A driver that loses its endpoint may never report BufferEnd.
                        if (elapsed >= 500) throw new IOException("Audio queue stalled.");
                        wake.WaitOne(Math.Min(output.MaxWaitMs, 500 - elapsed));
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
                // Reopen the default endpoint once per undrained burst.
                // A later gesture can always start a new session after a disconnect.
                lock (gate)
                {
                    // An old open or submit can fail after Stop queued a new
                    // gesture. Only cancel the generation that actually failed.
                    if (disposed || operationGeneration != generation) return;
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
        releaseAfterDrain = true;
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
    public float ReelSpeed { get; init; }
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
            SoundCue.Chain or SoundCue.Rewind or SoundCue.Rail => 48,
            SoundCue.Latch => 75,
            SoundCue.Bounce or SoundCue.Pop or SoundCue.Wood => 110,
            SoundCue.Step => 260,
            SoundCue.Drag or SoundCue.Flutter or SoundCue.YarnRoll => 420,
            SoundCue.Rub => 315,
            SoundCue.Enter or SoundCue.Exit => 550,
            SoundCue.BubbleBlow => 330,
            SoundCue.Goal or SoundCue.Complete or SoundCue.Victory => 750,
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
