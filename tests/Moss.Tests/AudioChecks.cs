using Moss.Core;
using Moss.Windows;

public static class AudioChecks
{
    // Exercise the same effects and PCM mixer used by the desktop without
    // opening an output endpoint or modifying machine audio settings.
    public static void Run()
    {
        var voices = new HashSet<int>();
        foreach (var pet in Enum.GetValues<Species>())
        {
            foreach (var action in Enum.GetValues<Act>())
            {
                var sound = new SoundEvent(pet, action);
                var samples = CheckRender(sound);
                if (action != Act.Speak) continue;
                var fingerprint = new HashCode();
                foreach (var sample in samples) fingerprint.Add(sample);
                Require(voices.Add(fingerprint.ToHashCode()), $"Duplicated voice for {pet}");
                Require(!samples.SequenceEqual(SoundDesign.Render(sound, 42)), $"No voice variation for {pet}");
            }
            foreach (var cue in Enum.GetValues<SoundCue>())
                CheckRender(new SoundEvent(pet, cue));
        }
        CheckLevels();
        CheckCooldown();
    }

    private static float[] CheckRender(SoundEvent sound)
    {
        float[] clip = SoundDesign.Render(sound, 41);
        Require(clip.Length is > 480 and < SoundMixer.Rate * 3, $"Unexpected length for {sound}");
        Require(clip[0] == 0 && clip[^1] == 0, $"Unfaded edge for {sound}");
        var mixer = new SoundMixer();
        mixer.Add(clip);
        short[] pcm = new short[clip.Length];
        Require(mixer.Read(pcm, 100) && !mixer.Active, $"Incomplete playback for {sound}");
        double energy = 0;
        for (int i = 0; i < clip.Length; i++)
        {
            if (!float.IsFinite(clip[i]) || Math.Abs(clip[i]) > .551f || Math.Abs((int)pcm[i]) > 26000)
                throw new Exception($"Invalid sample in {sound}");
            energy += pcm[i] * (double)pcm[i];
        }
        double rms = Math.Sqrt(energy / pcm.Length);
        Require(rms is > 50 and < 3600, $"Unexpected loudness for {sound}: {rms}");
        return clip;
    }

    private static void CheckLevels()
    {
        using var sounds = new PetSounds();
        sounds.Volume = 123;
        Require(sounds.Volume == 100, "Volume ceiling");
        sounds.Volume = -30;
        Require(sounds.Volume == 0, "Volume floor");

        static int SampleAt(int volume)
        {
            var mixer = new SoundMixer();
            mixer.Add([.25f]);
            Span<short> output = stackalloc short[1];
            mixer.Read(output, volume);
            return output[0];
        }
        Require(SampleAt(0) == 0 && Math.Abs(SampleAt(50) * 2 - SampleAt(100)) <= 1, "Local volume scaling");

        var mix = new SoundMixer();
        var signal = Enumerable.Repeat(.55f, 1800).ToArray();
        for (int i = 0; i < 12; i++) mix.Add(signal);
        short[] block = new short[500];
        mix.Read(block, 100);
        Require(block.All(v => v is > 24000 and <= 26000), "Simultaneous effects overloaded the mixer");
        mix.Read(block, 50);
        Require(block[0] > 24000 && block[^1] is > 12000 and <= 13000, "Abrupt volume change");
        mix.FadeOut();
        mix.Read(block, 50);
        Require(block[0] > 12000 && block[^1] == 0 && !mix.Active, "Missing stop fade");
        Require(!mix.Read(block, 50) && block.All(v => v == 0), "Stale device buffer");
    }

    private static void CheckCooldown()
    {
        var gate = new SoundCooldown();
        var step = new SoundEvent(Species.Bean, SoundCue.Step);
        Require(gate.Accept(step, 0) && !gate.Accept(step, 35) && gate.Accept(step, 300), "Repeated steps");
        Require(gate.Accept(new(Species.Bean, Act.Kick), 301) &&
            !gate.Accept(new(Species.Bean, SoundCue.Kick), 302), "Duplicate contact");
        Require(gate.Accept(new(Species.Bean, SoundCue.Goal), 303), "Suppressed goal");
        var busy = new SoundEvent(Species.Bean, Act.Busy);
        Require(gate.Accept(busy, 310) && !gate.Accept(busy, 2100), "Busy notification repeated");
        gate.Clear();
        Require(gate.Accept(busy, 2110), "Stale cooldown after stop");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
