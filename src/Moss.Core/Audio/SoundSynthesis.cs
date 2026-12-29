using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Moss.Core;

internal sealed partial class SoundDesign
{
    private const int Rate = SoundMixer.Rate;
    private float[] mix = [];

    // Repeated touches reuse the embedded PCM. Start and length select short
    // articulations, with a soft release at the cut even inside another layer.
    private static readonly ConcurrentDictionary<string, short[]> clips = new();

    // Two individual beads followed by the continuous sound of the reel.
    // Cache the short, overlapping grains. A fast pull should play through
    // the existing mixer without restarting a device or looping a long tail.
    private static readonly ConcurrentDictionary<int, float[]> chainGrains = new();
    private static readonly ConcurrentDictionary<(SoundCue Cue, int Speed, int Take), float[]> mechanics = new();

    // The winding cassette and the rail have very different speeds. Cross
    // short overlapping cuts of each recording, leaving the latch a one-shot.
    private static float[] Mechanism(SoundCue cue, float speed, int seed)
    {
        int band = cue switch
        {
            SoundCue.Latch => 0,
            SoundCue.Rail => speed switch { < 90 => 0, < 310 => 1, < 750 => 2, _ => 3 },
            _ => speed switch { < 300 => 0, < 950 => 1, < 2600 => 2, _ => 3 }
        };
        return mechanics.GetOrAdd((cue, band, seed & 3), static key =>
        {
            var (cue, band, take) = key;
            var foley = new SoundDesign(Species.Cat, null, 3943 + 4 * band + take);
            if (cue == SoundCue.Latch)
            {
                foley.Sample("Magnet", .84 + .025 * take, start: .034);
                foley.Hit(.011, .075, 185, .044);
                return foley.Finish(.036);
            }

            bool rail = cue == SoundCue.Rail;
            double rate = rail ? .67 + .14 * band : .87 + .19 * band;
            double start = rail ? .154 * take : .053 + .17 * take;
            foley.Sample(rail ? "Rail" : "Wind", rate, start: start, length: (rail ? .137 : .106) * rate);
            return foley.Finish(rail ? .008 + .004 * band : .016 + .007 * band);
        });
    }

    private static float[] Chain(float speed, int seed)
    {
        int band = speed switch { < 110 => 0, < 350 => 1, < 800 => 2, _ => 3 };
        return chainGrains.GetOrAdd(band * 4 + (seed & 3), static index =>
        {
            int take = index % 4;
            int speedBand = index / 4;
            var foley = new SoundDesign(Species.Cat, null, 7907 + index);
            if (speedBand == 0)
                foley.Sample("Chain", .91 + .028 * take, start: .125 * (take % 2), length: .119);
            else
            {
                double rate = .54 + .18 * speedBand;
                foley.Sample("Chain", rate, start: .25 + .15 * take, length: .102 * rate);
            }
            return foley.Finish(.019 + .009 * speedBand);
        });
    }

    private static short[] LoadClip(string name)
    {
        using var stream = typeof(SoundDesign).Assembly.GetManifestResourceStream($"Voice.{name}");
        if (stream == null || stream.Length is < 4 or > Rate * 6 || (stream.Length & 1) != 0) return [];
        var pcm = new short[stream.Length / 2];
        stream.ReadExactly(MemoryMarshal.AsBytes(pcm.AsSpan()));
        return pcm;
    }

    private bool Sample(string name, double speed = 1, double at = 0, double amount = 1,
        double start = 0, double length = 3)
    {
        var pcm = clips.GetOrAdd(name, LoadClip);
        speed *= register + .66 * (pitch - register);
        int first = (int)(start * Rate);
        int count = (int)(Math.Min(pcm.Length - first - 1, length * Rate) / speed);
        if (count < 2) return false;
        var output = Layer(at, count);
        for (int i = 0; i < output.Length; i++)
        {
            double p = first + i * speed;
            int a = (int)p;
            double sample = pcm[a] + (pcm[a + 1] - pcm[a]) * (p - a);
            // Ease both ends to zero slope, including cuts in the middle of
            // a continuous purr. Keep the attack short enough for a fingertip.
            double fade = Math.Min(1, Math.Min(i / 96d, (count - i - 1) / 552d));
            fade *= fade * (3 - 2 * fade);
            output[i] += (float)(sample * fade * amount / 32768);
        }
        return true;
    }

    private Span<float> Layer(double at, double length) => Layer(at, (int)(length * Rate * time));

    private Span<float> Layer(double at, int count)
    {
        int offset = (int)(at * Rate * time);
        if (offset + count > mix.Length) Array.Resize(ref mix, offset + count);
        return mix.AsSpan(offset, count);
    }

    // A short pressure impulse excites the surface and its first inharmonic
    // modes. Air bubbles rise in pitch where soft impacts settle downward.
    private void Hit(double at, double length, double hz, double amount, double hard = .22, bool bubble = false)
    {
        var output = Layer(at, length);
        double phase = 0;
        double step = Math.Tau * hz * pitch * (.96 + .08 * random.NextDouble()) / Rate;
        for (int i = 0; i < output.Length; i++)
        {
            double u = (double)i / output.Length;
            double decay = Math.Exp(-4.9 * u);
            phase += step * (bubble ? .68 + 2.04 * u : 1 + .76 * (1 - hard) * decay * decay);
            double modes = Math.Sin(phase) + hard * decay * (.72 * Math.Sin(phase * 1.63) + .4 * Math.Sin(phase * 2.47));
            double transient = hard * 1.68 * decay * decay * (random.NextDouble() - .5);
            double gain = Math.Min(1, i / 42d) * Math.Min(1, 8 * (1 - u)) * decay;
            output[i] += (float)(amount * gain * (modes + transient));
        }
    }

    // Crossfade two noise bands so a brush stroke changes colour as it slows.
    private void Brush(double at, double length, double hz, double amount, double flutter = 0)
    {
        var output = Layer(at, length);
        var low = new Band(hz * .52 * pitch, .89);
        var high = new Band(hz * 1.35 * pitch, 1.53);
        double grain = 0, warm = 0;
        for (int i = 0; i < output.Length; i++)
        {
            double u = (double)i / output.Length;
            grain += .02 * (random.NextDouble() - .5 - grain);
            double noise = 2 * random.NextDouble() - 1;
            warm += .29 * (noise - warm);
            double air = low.Filter(warm) * (.63 + u) + high.Filter(warm) * (.85 - .76 * u);
            double pulse = flutter == 0 ? 1 : .68 + .32 * Math.Cos(Math.Tau * flutter * i / Rate);
            output[i] += (float)(amount * air * pulse * Math.Sin(Math.PI * u) * (1 + 2.8 * grain));
        }
    }

    // Excite the throat and mouth separately. The call opens up in the
    // middle, then recedes into breath with a small amount of pitch jitter.
    private void Call(double at, double length, double start, double end, double bend, double amount, double flutter = 0)
    {
        var output = Layer(at, length);
        var throat = new Band(body.Throat * .67, 1.6);
        var mouth = new Band(body.Throat * 1.38, 2.1);
        double phase = 0, jitter = 0;
        for (int i = 0; i < output.Length; i++)
        {
            double u = (double)i / output.Length, t = (double)i / Rate;
            double open = Math.Sin(Math.PI * u);
            double air = 2 * random.NextDouble() - 1;
            jitter += .025 * (air - jitter);
            double hz = start + (end - start) * u + open * bend;
            hz *= pitch * (1 + jitter * (.06 + .31 * body.Rasp) + .014 * Math.Sin(31 * t));
            phase += Math.Tau * hz / Rate;
            double source = Math.Sin(phase) + body.Rasp * (.62 * Math.Sin(phase * 2) + .47 * Math.Sin(phase * 3));
            source += air * (.042 + body.Rasp * .28 + .12 * (1 - open));
            double voice = .57 * source + .63 * throat.Filter(source) + (.32 + .67 * open) * mouth.Filter(source);
            double pulse = flutter == 0 ? 1 : .67 + .33 * Math.Cos(Math.Tau * t * flutter);
            double envelope = Math.Min(1, 7 * u) * Math.Min(1, 2.45 * (1 - u));
            output[i] += (float)(amount * voice * pulse * envelope * (.62 + .38 * open));
        }
    }

    private float[] Finish(double target)
    {
        double previous = 0, dc = 0, peak = 0, power = 0;
        for (int i = 0; i < mix.Length; i++)
        {
            double original = mix[i];
            dc = original - previous + .994 * dc;
            previous = original;
            // Two quiet early reflections keep the source close and dry.
            double value = dc + (i >= 167 ? .093 * mix[i - 167] : 0) + (i >= 293 ? .043 * mix[i - 293] : 0);
            double fade = Math.Min(1, i / 74d) * Math.Min(1, (mix.Length - 1 - i) / 312d);
            mix[i] = (float)(value * fade);
            power += mix[i] * mix[i];
            peak = Math.Max(peak, Math.Abs(mix[i]));
        }
        // Match loudness within each type of effect while leaving headroom
        // for short transients and simultaneous gestures.
        double rms = Math.Sqrt(power / mix.Length);
        float gain = (float)Math.Min(.55 / Math.Max(peak, 1e-6), target * (.93 + .14 * random.NextDouble()) / Math.Max(rms, 1e-6));
        for (int i = 0; i < mix.Length; i++) mix[i] *= gain;
        return mix;
    }

    // Constant-peak biquad band-pass filter.
    private struct Band
    {
        private readonly double a, b, c;
        private double x1, x2, y1, y2;

        public Band(double hz, double q)
        {
            double angle = Math.Tau * Math.Clamp(hz, 60, Rate * .4) / Rate;
            double alpha = Math.Sin(angle) / (2 * q);
            a = alpha / (1 + alpha);
            b = 2 * Math.Cos(angle) / (1 + alpha);
            c = (1 - alpha) / (1 + alpha);
        }

        public double Filter(double x)
        {
            double y = a * (x - x2) + b * y1 - c * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }
}
