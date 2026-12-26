using System.Runtime.InteropServices;

namespace Moss.Windows;

// Stream a single short-lived, shared-mode output. No device is opened until
// an enabled effect arrives. The ring is owned solely by the playback worker.
internal static unsafe class WaveOutput
{
    internal delegate bool Fill(Span<short> output);

    private const int Frames = SoundMixer.Rate / 80;
    private const int Buffers = 3;
    private const int InQueue = 0x10;
    private const uint CallbackEvent = 0x50000;

    public static bool Play(Fill fill)
    {
        using var changed = new AutoResetEvent(false);
        var format = new WaveFormat
        {
            Type = 1, Channels = 1, Rate = SoundMixer.Rate, BytesPerSecond = SoundMixer.Rate * 2,
            Alignment = 2, Bits = 16
        };
        if (waveOutOpen(out nint device, uint.MaxValue, ref format,
                changed.SafeWaitHandle.DangerousGetHandle(), 0, CallbackEvent) != 0) return false;

        Header* ring = stackalloc Header[Buffers];
        short* audio = stackalloc short[Buffers * Frames];
        int prepared = 0;
        try
        {
            for (; prepared < Buffers; prepared++)
            {
                ring[prepared] = new Header { Data = audio + prepared * Frames, Length = Frames * 2 };
                if (waveOutPrepareHeader(device, ring + prepared, sizeof(Header)) != 0) return false;
            }

            for (int i = 0; ; i = (i + 1) % Buffers)
            {
                while ((ring[i].Flags & InQueue) != 0)
                    if (!changed.WaitOne(500)) return false;
                if (!fill(new Span<short>(ring[i].Data, Frames))) break;
                if (waveOutWrite(device, ring + i, sizeof(Header)) != 0) return false;
            }
            for (int i = 0; i < Buffers; i++)
                while ((ring[i].Flags & InQueue) != 0)
                    if (!changed.WaitOne(500)) return false;
            return true;
        }
        finally
        {
            // Return every outstanding block before the stack buffers expire,
            // including paths where a driver disconnected during playback.
            waveOutReset(device);
            for (int i = 0; i < prepared; i++)
                waveOutUnprepareHeader(device, ring + i, sizeof(Header));
            waveOutClose(device);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        public ushort Type, Channels;
        public uint Rate, BytesPerSecond;
        public ushort Alignment, Bits, Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public short* Data;
        public int Length, Recorded;
        public nint User;
        public volatile int Flags;
        public int Loops;
        public nint Next, Reserved;
    }

    [DllImport("winmm.dll")]
    private static extern int waveOutOpen(out nint device, uint id, ref WaveFormat format,
        nint callback, nint instance, uint flags);
    [DllImport("winmm.dll")]
    private static extern int waveOutPrepareHeader(nint device, Header* header, int size);
    [DllImport("winmm.dll")]
    private static extern int waveOutWrite(nint device, Header* header, int size);
    [DllImport("winmm.dll")]
    private static extern int waveOutReset(nint device);
    [DllImport("winmm.dll")]
    private static extern int waveOutUnprepareHeader(nint device, Header* header, int size);
    [DllImport("winmm.dll")]
    private static extern int waveOutClose(nint device);
}
