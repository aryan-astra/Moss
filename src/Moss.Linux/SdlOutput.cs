using System.Runtime.InteropServices;
using Moss.Core;

namespace Moss.Linux;

// SDL copies each block before Submit returns. Only the effects thread opens,
// polls or releases the default device. No callback into the managed runtime.
internal sealed class SdlOutput : IEffectOutput
{
    const string Lib = "libSDL2-2.0.so.0";
    const uint Audio = 0x10;
    const int Bytes = IEffectOutput.Frames * sizeof(short);
    uint device;

    [StructLayout(LayoutKind.Sequential)]
    struct Spec
    {
        public int Frequency;
        public ushort Format;
        public byte Channels, Silence;
        public ushort Samples, Padding;
        public uint Size;
        public nint Callback, UserData;
    }

    internal SdlOutput()
    {
        if (SDL_InitSubSystem(Audio) != 0) throw Error();
        try
        {
            var spec = new Spec { Frequency = SoundMixer.Rate, Format = 0x8010, Channels = 1, Samples = 256 };
            device = SDL_OpenAudioDevice(0, 0, in spec, 0, 0);
            if (device == 0) throw Error();
            Resume();
        }
        catch
        {
            if (device != 0) SDL_CloseAudioDevice(device);
            SDL_QuitSubSystem(Audio);
            throw;
        }
    }

    public int Pending => (int)((SDL_GetQueuedAudioSize(device) + Bytes - 1) / Bytes);
    public int MaxWaitMs => 10;
    public void Suspend() => SDL_PauseAudioDevice(device, 1);
    public void Resume() => SDL_PauseAudioDevice(device, 0);

    public unsafe void Submit(ReadOnlySpan<short> samples, bool last)
    {
        if (samples.Length != IEffectOutput.Frames) throw new ArgumentException(nameof(samples));
        fixed (short* data = samples)
            if (SDL_QueueAudio(device, data, Bytes) != 0) throw Error();
    }

    public void Dispose()
    {
        if (device == 0) return;
        SDL_CloseAudioDevice(device);
        SDL_QuitSubSystem(Audio);
        device = 0;
    }

    static IOException Error() => new(Marshal.PtrToStringUTF8(SDL_GetError()) ?? "Audio unavailable");
    [DllImport(Lib)] static extern int SDL_InitSubSystem(uint flags);
    [DllImport(Lib)] static extern void SDL_QuitSubSystem(uint flags);
    [DllImport(Lib)] static extern uint SDL_OpenAudioDevice(nint name, int capture, in Spec desired, nint obtained, int allowed);
    [DllImport(Lib)] static extern uint SDL_GetQueuedAudioSize(uint id);
    [DllImport(Lib)] static extern unsafe int SDL_QueueAudio(uint id, short* data, uint bytes);
    [DllImport(Lib)] static extern void SDL_PauseAudioDevice(uint id, int pause);
    [DllImport(Lib)] static extern void SDL_CloseAudioDevice(uint id);
    [DllImport(Lib)] static extern nint SDL_GetError();
}
