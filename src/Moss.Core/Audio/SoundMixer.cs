namespace Moss.Core;

// Each effect owns its release tail. Mouse input, voice and toy sounds can
// overlap, with one limiter and a local gain ramp after the sum.
internal sealed class SoundMixer
{
    public const int Rate = 24000;
    private const int Fade = Rate / 60;
    private readonly List<Track> tracks = new(12);
    private float gain;

    private sealed class Track(float[] samples)
    {
        public readonly float[] Samples = samples;
        public int Position;
        public int Remaining = int.MaxValue;
    }

    public bool Active => tracks.Count > 0;

    public void Add(float[] samples)
    {
        if (samples.Length > 0 && tracks.Count < 12)
            tracks.Add(new Track(samples));
    }

    public void Clear() => tracks.Clear();

    // A release is only meaningful on the device that played the attack.
    // A new gesture may already have added fresh tracks during a reconnect.
    public void DiscardFades() => tracks.RemoveAll(static track => track.Remaining <= Fade);

    public void FadeOut()
    {
        // A stop can arrive while the device is opening. Fading a queued
        // track would play its attack after the user muted or paused Moss.
        tracks.RemoveAll(static track => track.Position == 0);
        foreach (var track in tracks)
            track.Remaining = Math.Min(Fade, track.Remaining);
    }

    public bool Read(Span<short> output, int volume)
    {
        output.Clear();
        if (!Active) return false;
        float target = Math.Clamp(volume, 0, 100) * .01f;
        // Each read is a 10 ms audio block. Keep the steady-state path allocation-free.
        bool starting = true;
        foreach (var track in tracks)
            if (track.Position != 0) { starting = false; break; }
        if (starting) gain = target;
        for (int i = 0; i < output.Length && tracks.Count > 0; i++)
        {
            float sample = 0;
            for (int j = tracks.Count - 1; j >= 0; j--)
            {
                var track = tracks[j];
                float level = track.Remaining >= Fade ? 1 : (float)track.Remaining / Fade;
                sample += level * track.Samples[track.Position++];
                if (--track.Remaining <= 0 || track.Position == track.Samples.Length)
                    tracks.RemoveAt(j);
            }
            gain += Math.Clamp(target - gain, -1f / Fade, 1f / Fade);
            output[i] = (short)(26000 * gain * MathF.Tanh(sample));
        }
        return true;
    }
}
