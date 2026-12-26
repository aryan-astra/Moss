using Moss.Core;

namespace Moss.Windows;

internal sealed class PetSounds : IDisposable
{
    private readonly object gate = new();
    private readonly SoundMixer mixer = new();
    private readonly SoundCooldown cooldown = new();
    private int generation;
    private long retryAt;
    private bool running, disposed;
    private int volume = 45;

    public int Volume
    {
        get { lock (gate) return volume; }
        set
        {
            lock (gate)
            {
                volume = Math.Clamp(value, 0, 100);
                if (volume == 0) Silence();
            }
        }
    }

    public void Play(Species pet, Act action, string? breed = null) => Queue(new(pet, action, breed));
    public void Play(Species pet, SoundCue cue, string? breed = null) => Queue(new(pet, cue, breed));

    private void Queue(SoundEvent sound)
    {
        int ticket;
        lock (gate)
        {
            long now = Environment.TickCount64;
            if (disposed || volume == 0 || now < retryAt || !cooldown.Accept(sound, now)) return;
            ticket = generation;
        }

        // Synthesis and device setup both stay off the desktop thread. Reject
        // late renders after mute, pause, or shutdown.
        _ = Task.Run(() =>
        {
            float[] samples = SoundDesign.Render(sound, Random.Shared.Next());
            lock (gate)
            {
                if (ticket != generation) return;
                mixer.Add(samples);
                if (running) return;
                running = true;
            }
            Pump();
        });
    }

    private void Pump()
    {
        while (true)
        {
            bool played = WaveOutput.Play(Read);
            lock (gate)
            {
                if (!played)
                {
                    // Headphones disconnected, or no audio service. Drop stale
                    // effects and let a later interaction try the default device.
                    retryAt = Environment.TickCount64 + 2000;
                    generation++;
                    mixer.Clear();
                }
                // Another effect can arrive as the last device buffer drains.
                if (mixer.Active) continue;
                running = false;
                return;
            }
        }
    }

    private bool Read(Span<short> output)
    {
        lock (gate) return mixer.Read(output, volume);
    }

    private void Silence()
    {
        generation++;
        cooldown.Clear();
        mixer.FadeOut();
    }

    public void Stop()
    {
        lock (gate) Silence();
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            Silence();
        }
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
