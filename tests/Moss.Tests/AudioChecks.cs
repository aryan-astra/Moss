using Moss.Core;
using Moss.Windows;

public static class AudioChecks
{
    // Exercise the same effects and PCM mixer used by the desktop without
    // opening an output endpoint or modifying machine audio settings.
    public static void Run()
    {
        CheckDefaults();
        foreach (var pet in Enum.GetValues<Species>())
        {
            foreach (var action in Enum.GetValues<Act>())
            {
                if (!VoiceActions.Contains(action)) CheckRender(new(pet, action));
            }
            foreach (var cue in Enum.GetValues<SoundCue>())
                CheckRender(new SoundEvent(pet, cue));
        }
        CheckLevels();
        CheckFootfalls();
        CheckReel();
        CheckCooldown();
        CheckFelineGestures();
        CheckAllVoices();
        CheckVisitorContacts();
        CheckHomesAndGames();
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
            "Paw", "PawBrush", "Mew", "Mrow", "Trill", "Chirp", "Frog", "Capybara", "Shell",
            "Fold", "Peep", "Paper", "Silk", "Snuffle", "Hoot", "Chain", "Wind", "Magnet", "Rail" })
        {
            using var pcm = typeof(PetSounds).Assembly.GetManifestResourceStream($"Voice.{layer}");
            Require(pcm is { Length: > 1000 and < 48000 } && pcm.Length % 2 == 0, $"Missing tactile layer {layer}");
        }
    }

    private static readonly Act[] VoiceActions = [Act.Speak, Act.Pat, Act.Dizzy];

    private static void CheckFootfalls()
    {
        // Check the final RMS, including the gaps between contacts. The first
        // stride and each repeating step take different paths on the desktop.
        static double Level(SoundEvent sound) => Math.Sqrt(CheckRender(sound).Average(v => v * v));
        foreach (var pet in Roster.Companions)
        {
            string? breed = pet.Guest ? pet.Id : null;
            double step = Level(new(pet.Pet, SoundCue.Step, breed));
            double walk = Level(new(pet.Pet, Act.Walk, breed));
            double run = Level(new(pet.Pet, Act.Run, breed));
            double bound = Level(new(pet.Pet, Act.Bound, breed));
            Require(step is > .005 and < .007 && walk is > .006 and < .008 &&
                run is > .008 and < .011 && bound is > .011 and < .014,
                $"Unexpected footfall levels for {pet.Id}: {step}, {walk}, {run}, {bound}");
        }
    }

    private static void CheckReel()
    {
        double previous = 0;
        foreach (float speed in new[] { 40f, 165f, 500f, 950f })
        {
            var cue = new SoundEvent(Species.Bean, SoundCue.Chain) { ReelSpeed = speed };
            var sound = CheckRender(cue);
            double power = sound.Average(v => v * v);
            Require(power > previous, $"Missing dynamics for {speed} px/s");
            previous = power;
            for (int i = 0; i < 4; ++i)
            {
                var take = SoundDesign.Render(cue, i);
                Require(take.Length is > 1800 and < 3500 && take[0] == 0 && take[^1] == 0 &&
                    take.All(v => float.IsFinite(v) && Math.Abs(v) <= .551f), "Broken chain sample");
                Require(ReferenceEquals(take, SoundDesign.Render(cue with { Breed = "otter" }, i)),
                    "The same chain sound was rebuilt for a different pet");
            }
        }

        foreach (SoundCue cue in new[] { SoundCue.Rewind, SoundCue.Rail })
        {
            double level = 0;
            foreach (float speed in cue == SoundCue.Rail
                ? new[] { 60, 200, 450, 850 } : new[] { 60, 305, 950, 3200 })
            {
                var sample = new SoundEvent(Species.Cat, cue) { ReelSpeed = speed };
                var clip = CheckRender(sample);
                double rms = Math.Sqrt(clip.Average(x => x * x));
                Require(rms > level && rms < .048 && clip.Length < SoundMixer.Rate * .16,
                    $"Noisy or unresponsive {cue} at {speed}");
                Require(ReferenceEquals(clip, SoundDesign.Render(sample with { Pet = Species.Bean }, 41)),
                    $"Redundant {cue} render");
                level = rms;
            }
        }

        // Travel in each direction triggers a bounded cadence regardless
        // of display Hz. Holding the globe or a stopped rail stays silent.
        foreach (int hz in new[] { 30, 60, 144, 360, 1000 })
        {
            var sound = new ReelFoley();
            var p = new System.Numerics.Vector2(0, PullCord.RestLength);
            sound.Reset(p, 0);
            int ticks = 0, reverse = 0;
            for (int i = 1; i <= 3 * hz; ++i)
            {
                var point = p with { Y = p.Y + 480f * Math.Min(hz, Math.Min(i, 3 * hz - i)) / hz };
                if (sound.Pull(point, i / (double)hz) is not float speed) continue;
                Require(i <= hz ? Math.Abs(speed - 480) < 1 : i > hz * 2 && Math.Abs(speed + 480) < 1,
                    $"Wrong reel direction or rattle at rest at {hz} Hz");
                if (speed > 0) ticks++; else reverse++;
            }
            Require(ticks is >= 10 and <= 15 && reverse is >= 10 and <= 15, $"Unexpected chain cadence at {hz} Hz");
            sound.Reset(p, 4);
            Require(sound.Pull(p with { Y = 560 }, 4.5) == null, "A stalled clock fired a reel sound");
            Require(sound.Pull(p with { Y = 606 }, 4.52) > 800, "Missed a fast release between ticks");
            sound.Release(p with { Y = 606 }, 4.52);
            Require(sound.Wind(p with { Y = 575 }, 4.56) > 700, "Missed the motor after release");
            Require(sound.Wind(p, 4.68) > 3000, "Missed the end of a fast return");
            Require(sound.Wind(p with { Y = 68 }, 4.79) == null, "Played the motor on the rebound");
            sound.Reset(2, 5);
            Require(sound.Slide(4, 5.02) == null && sound.Slide(-37, 5.05) > 1200 &&
                sound.Slide(-37, 5.14) == null, "Rail direction or stop");
        }
    }

    private static void CheckAllVoices()
    {
        // Ducky and Midnight are legacy guests without a stored breed.
        var voices = new HashSet<(Act, int)>();
        foreach (var pet in Roster.Companions)
        {
            foreach (var action in VoiceActions)
            {
                var sound = new SoundEvent(pet.Pet, action, pet.Guest ? pet.Id : null);
                var samples = CheckRender(sound);
                var fingerprint = new HashCode();
                foreach (var sample in samples) fingerprint.Add(sample);
                Require(voices.Add((action, fingerprint.ToHashCode())), $"Duplicated {action} for {pet.Id}");
                Require(!samples.SequenceEqual(SoundDesign.Render(sound, 42)), $"No {action} variation for {pet.Id}");
            }
            if (!pet.Guest) continue;
            CheckRender(new(pet.Pet, SoundCue.Land, pet.Id));
            CheckRender(new(pet.Pet, SoundCue.Victory, pet.Id));
            CheckRender(new(pet.Pet, SoundCue.Rub, pet.Id));
        }
    }

    private static void CheckVisitorContacts()
    {
        foreach (string id in new[] { "possum", "otter", "bao", "clippy", "dot", "merlin", "rocky", "f1" })
        {
            var pet = Roster.Companions.Single(p => p.Id == id);
            var habit = Personality.For(pet.Select(new Preferences())).Habit;
            SoundEvent[] sounds = [new(pet.Pet, habit, id), new(pet.Pet, Act.Both, id),
                new(pet.Pet, SoundCue.Step, id), new(pet.Pet, SoundCue.Rub, id),
                new(pet.Pet, SoundCue.Land, id), new(pet.Pet, SoundCue.Victory, id)];
            foreach (var sound in sounds)
            {
                var samples = CheckRender(sound);
                var resident = SoundDesign.Render(sound with { Breed = null }, 41);
                Require(!samples.SequenceEqual(resident), $"Resident sound leaked into {sound}");
            }
        }
    }

    private static void CheckHomesAndGames()
    {
        var finishes = new List<float[]>();
        foreach (var pet in Enum.GetValues<Species>())
        {
            float[] Render(SoundCue cue) => SoundDesign.Render(new(pet, cue), 41);
            var finish = Render(SoundCue.Complete);
            Require(!finishes.Any(other => finish.SequenceEqual(other)), $"Shared home finish for {pet}");
            finishes.Add(finish);
            Require(!finish.SequenceEqual(Render(SoundCue.Victory)), $"Played home finish after a win for {pet}");
            Require(!Render(SoundCue.Enter).SequenceEqual(Render(SoundCue.Exit)), $"Matched entry and exit for {pet}");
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
        var chain = new SoundEvent(Species.Bean, SoundCue.Chain);
        Require(gate.Accept(chain, 0) && !gate.Accept(chain, 30) && gate.Accept(chain, 64),
            "Chain retrigger window lost short bursts");
        var step = new SoundEvent(Species.Bean, SoundCue.Step);
        Require(gate.Accept(step, 0) && !gate.Accept(step, 35) && gate.Accept(step, 300), "Repeated steps");
        Require(gate.Accept(new(Species.Bean, Act.Kick), 301) &&
            !gate.Accept(new(Species.Bean, SoundCue.Kick), 302), "Duplicate contact");
        Require(gate.Accept(new(Species.Bean, SoundCue.Goal), 303), "Suppressed goal");
        var win = new SoundEvent(Species.Bean, SoundCue.Victory);
        Require(gate.Accept(win, 304) && !gate.Accept(win, 504), "Missing or repeated celebration");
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
