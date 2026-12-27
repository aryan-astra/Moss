using Moss.Core;
using Moss.Windows;

public static class AudioChecks
{
    // Exercise the same effects and PCM mixer used by the desktop without
    // opening an output endpoint or modifying machine audio settings.
    public static void Run()
    {
        CheckDefaults();
        var voices = new HashSet<(Act, int)>();
        foreach (var pet in Enum.GetValues<Species>())
        {
            foreach (var action in Enum.GetValues<Act>())
            {
                var sound = new SoundEvent(pet, action);
                var samples = CheckRender(sound);
                if (action is not (Act.Speak or Act.Pat or Act.Dizzy)) continue;
                var fingerprint = new HashCode();
                foreach (var sample in samples) fingerprint.Add(sample);
                Require(voices.Add((action, fingerprint.ToHashCode())), $"Duplicated {action} for {pet}");
                Require(!samples.SequenceEqual(SoundDesign.Render(sound, 42)), $"No {action} variation for {pet}");
            }
            foreach (var cue in Enum.GetValues<SoundCue>())
                CheckRender(new SoundEvent(pet, cue));
        }
        CheckLevels();
        CheckCooldown();
        CheckFelineGestures();
        CheckGuestVoices();
    }

    private static void CheckDefaults()
    {
        var initial = System.Text.Json.JsonSerializer.Deserialize<Preferences>("{}")!;
        Require(initial.Sound && initial.Volume is > 0 and <= 100, "New profiles need audible interaction sounds");
        var muted = System.Text.Json.JsonSerializer.Deserialize<Preferences>("""{"Sound":false,"Volume":0}""")!;
        Require(!muted.Sound && muted.Volume == 0, "Explicit mute lost during load");
        var audible = initial with { Media = true, Volume = 45 };
        Require(CompanionApp.EffectiveVolume(audible, true) == 11 &&
            CompanionApp.EffectiveVolume(audible, false) == 45, "Restore volume as soon as media pauses");
        Require(CompanionApp.EffectiveVolume(audible with { Media = false }, true) == 45 &&
            CompanionApp.EffectiveVolume(audible with { Volume = 1 }, true) == 1, "Unexpected media attenuation");
        Require(CompanionApp.EffectiveVolume(audible with { Volume = 0 }, true) == 0 &&
            CompanionApp.EffectiveVolume(audible with { Sound = false }, false) == 0, "Mute must override playback");
        foreach (string layer in new[] { "Cushion", "Wool", "Wings", "Bubble", "Timber", "Hinge", "Latch",
            "Paw", "PawBrush", "Mew", "Mrow", "Trill", "Chirp", "Frog", "Capybara", "Shell" })
        {
            using var pcm = typeof(PetSounds).Assembly.GetManifestResourceStream($"Voice.{layer}");
            Require(pcm is { Length: > 1000 and < 48000 } && pcm.Length % 2 == 0, $"Missing tactile layer {layer}");
        }
    }

    private static void CheckGuestVoices()
    {
        foreach (var pet in Roster.Companions.Where(pet => pet.Breed != null))
        {
            foreach (var action in new[] { Act.Speak, Act.Pat, Act.Dizzy })
            {
                var guest = CheckRender(new(pet.Pet, action, pet.Breed));
                var resident = SoundDesign.Render(new(pet.Pet, action), 41);
                Require(!guest.SequenceEqual(resident), $"No distinct {action} for {pet.Id}");
            }
            CheckRender(new(pet.Pet, SoundCue.Land, pet.Breed));
        }
    }

    private static void CheckFelineGestures()
    {
        foreach (var pet in new[] { Species.Cat, Species.BlackCat })
        {
            var left = CheckRender(new(pet, Act.Left));
            var right = CheckRender(new(pet, Act.Right));
            var both = CheckRender(new(pet, Act.Both));
            Require(!left.SequenceEqual(right), "Left and right paw contacts matched");
            // Two distinct pad impacts in the first 140 ms.
            static float Peak(float[] samples, int start, int end) =>
                samples[(start * SoundMixer.Rate / 1000)..(end * SoundMixer.Rate / 1000)].Max(MathF.Abs);
            Require(Peak(both, 20, 53) > .04 && Peak(both, 85, 140) > 2 * Peak(left, 85, 140),
                $"No second paw contact for {pet}");
            var greeting = new SoundEvent(pet, Act.Speak);
            var lengths = Enumerable.Range(0, 16).Select(seed => SoundDesign.Render(greeting, seed).Length).ToArray();
            Require(lengths.Max() - lengths.Min() > SoundMixer.Rate / 16, $"Missing alternate call for {pet}");
            Require(CheckRender(new(pet, Act.Pat)).Length > SoundMixer.Rate / 2, "Cut off purr");
        }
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
        using var sounds = new PetSounds(_ => throw new InvalidOperationException("Unexpected audio device access"));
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

        var pending = new SoundMixer();
        pending.Add(SoundDesign.Render(new SoundEvent(Species.Mouse, SoundCue.Grab), 41));
        pending.FadeOut();
        short[] cancelled = new short[500];
        Require(!pending.Read(cancelled, 45) && cancelled.All(v => v == 0), "Played a queued attack after stop");

        // A newly queued tap must also be discarded when a different sound
        // is already playing and has a release tail to finish.
        pending.Add(Enumerable.Repeat(.2f, 700).ToArray());
        pending.Read(cancelled.AsSpan(0, 100), 45);
        pending.Add(Enumerable.Repeat(-.4f, 500).ToArray());
        pending.FadeOut();
        pending.Read(cancelled, 45);
        Require(cancelled[0] > 0 && cancelled.All(v => v >= 0) && !pending.Active, "Queued tap leaked into release");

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
        var rub = new SoundEvent(Species.Bean, SoundCue.Rub);
        Require(gate.Accept(rub, 2200) && !gate.Accept(rub, 2290) && gate.Accept(rub, 2550),
            "Repeated rubs overwhelmed the mix");
        Require(gate.Accept(new(Species.Bean, SoundCue.ButterflyCatch), 2600) &&
            gate.Accept(new(Species.Bean, SoundCue.ButterflyRelease), 2650), "Quick release was suppressed");
        var dizzy = new SoundEvent(Species.Bean, Act.Dizzy);
        Require(gate.Accept(dizzy, 2800) && !gate.Accept(dizzy, 3160), "Overlapping dizzy responses");
        gate.Clear();
        Require(gate.Accept(busy, 3170), "Stale cooldown after stop");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
