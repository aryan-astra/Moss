using System.ComponentModel;
using System.Media;
using Moss.Core;

namespace Moss.Windows;

internal sealed class PetSounds : IDisposable
{
    private const int Rate = 22050;
    private readonly object gate = new();
    private readonly SoundPlayer player = new();
    private int revision;
    private bool disposed;

    public void Play(Species pet, Act action)
    {
        var sounds = Choose(pet, action);
        if (sounds.Length == 0) return;

        // Keep synthesis and device startup off the desktop thread. A newer
        // gesture, mute or shutdown invalidates an unfinished sound.
        int ticket = Interlocked.Increment(ref revision);
        _ = Task.Run(() =>
        {
            if (Volatile.Read(ref revision) != ticket) return;
            var wave = Render(sounds);
            lock (gate)
            {
                if (disposed || revision != ticket) return;
                try
                {
                    player.Stream?.Dispose();
                    player.Stream = new MemoryStream(wave, writable: false);
                    player.Play();
                }
                catch (Exception e) when (e is InvalidOperationException or Win32Exception or IOException)
                {
                    // Audio is optional. The next gesture may have a new output device.
                }
            }
        });
    }

    public void Stop()
    {
        Interlocked.Increment(ref revision);
        lock (gate)
        {
            if (disposed || player.Stream is null) return;
            player.Stop();
            player.Stream.Dispose();
            player.Stream = null;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            Stop();
            disposed = true;
            player.Dispose();
        }
    }

    // A short sliding vocal sound or a puff of filtered air. Times in seconds,
    // pitches in Hz. Bend arches the pitch halfway between the two endpoints.
    private readonly record struct Puff(double At, double Length, double From, double To, double Gain,
        double Bend = 0, double Air = .08, double Edge = .2, double Flutter = 0);

    private static Puff[] Choose(Species pet, Act action)
    {
        double pitch = pet switch
        {
            Species.Bear or Species.Panda => .72,
            Species.Dog or Species.Penguin => .86,
            Species.Bird or Species.Axolotl => 1.35,
            Species.Bean or Species.Rabbit => 1.2,
            _ => 1
        };
        Puff Pad(double time, double gain) => new(time, .092, 292 * pitch, 93 * pitch, gain, Air: .37);

        return action switch
        {
            Act.Left => [Pad(0, .48)],
            Act.Right => [Pad(0, .53)],
            Act.Both => [Pad(0, .53), Pad(.075, .42)],
            Act.Roll => [new(0, .38, 145, 88, .55, Bend: 64, Air: .87, Flutter: 10), Pad(.36, .4)],
            Act.Tumble => [new(0, .4, 226, 88, .51, Air: .82), Pad(.38, .8), Pad(.53, .45)],
            Act.Purr => [new(0, .61, 94 * pitch, 82 * pitch, .8, Air: .4, Edge: .55, Flutter: 25),
                         new(.52, .62, 85 * pitch, 101 * pitch, .68, Air: .46, Edge: .5, Flutter: 23)],
            Act.Wake => [new(0, .45, 167 * pitch, 154 * pitch, .48, Bend: 97, Air: .62)],
            Act.Speak => Voice(pet),
            _ => []
        };
    }

    private static Puff[] Voice(Species pet) => pet switch
    {
        Species.Cat => [new(0, .48, 396, 289, .83, Bend: 226, Edge: .54)],
        Species.Bean => [new(0, .14, 510, 760, .65, Bend: 235, Edge: .05)],
        Species.Dog => [new(0, .22, 242, 139, .95, Bend: 73, Air: .29, Edge: .85),
                        new(.16, .12, 146, 85, .42, Air: .87)],
        Species.Bird => [new(0, .1, 1180, 1860, .45, Bend: 280, Edge: .03),
                         new(.14, .17, 1670, 970, .4, Bend: 335, Edge: .03)],
        Species.Octopus => [new(0, .22, 147, 389, .8, Bend: -52, Edge: .03)],
        Species.Rabbit => [new(0, .11, 330, 520, .78, Air: .96), new(.145, .13, 340, 465, .73, Air: .97)],
        Species.Penguin => [new(0, .34, 255, 281, .79, Bend: 94, Edge: 1, Flutter: 13)],
        Species.Duck => [new(0, .19, 328, 173, .87, Bend: 76, Air: .27, Edge: 1, Flutter: 36)],
        Species.Bear => [new(0, .46, 86, 74, .96, Bend: 35, Air: .33, Edge: .93, Flutter: 32)],
        Species.Fox => [new(0, .17, 459, 391, .74, Bend: 377, Air: .18, Edge: .65)],
        Species.Panda => [new(0, .29, 144, 318, .86, Bend: -51, Edge: .64, Flutter: 21)],
        Species.Axolotl => [new(0, .09, 676, 200, .72, Bend: -138, Edge: .06)],
        _ => []
    };

    private static byte[] Render(Puff[] sounds)
    {
        int samples = (int)(Rate * sounds.Max(s => s.At + s.Length));
        var mix = new float[samples];
        double variation = .97 + .06 * Random.Shared.NextDouble();
        foreach (var s in sounds)
        {
            int offset = (int)(Rate * s.At);
            int count = Math.Min(samples - offset, (int)(Rate * s.Length));
            double phase = 0, breath = 0;
            for (int i = 0; i < count; i++)
            {
                double time = (double)i / Rate, u = (double)i / (count - 1);
                double hz = s.From + (s.To - s.From) * u + s.Bend * Math.Sin(Math.PI * u);
                breath += .31 * (2 * Random.Shared.NextDouble() - 1 - breath);
                phase += Math.Tau * hz * variation * (1 + .05 * s.Edge * breath) / Rate;
                double tone = Math.Sin(phase) + s.Edge * (.62 * Math.Sin(2 * phase) + .38 * Math.Sin(3 * phase));
                double pulse = s.Flutter == 0 ? 1 : .67 + .33 * Math.Cos(Math.Tau * time * s.Flutter);
                double envelope = Math.Min(1, u * 8) * Math.Min(1, (1 - u) * 2.5);
                mix[offset + i] += (float)(s.Gain * envelope * pulse * ((1 - s.Air) * tone + s.Air * breath));
            }
        }

        // Mono 16-bit PCM, with a quiet peak ceiling even for overlapping taps.
        int bytes = samples * sizeof(short);
        var wave = new byte[44 + bytes];
        using var writer = new BinaryWriter(new MemoryStream(wave));
        writer.Write("RIFF"u8);
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(Rate);
        writer.Write(Rate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(bytes);
        foreach (float sample in mix)
            writer.Write((short)(4600 * Math.Tanh(sample)));
        return wave;
    }
}
