using Moss.Core;
using Vortice.Multimedia;
using Vortice.XAudio2;

namespace Moss.Windows;

// One default-device voice, owned exclusively by the playback worker. Native
// callbacks only signal the worker. No synthesis, IO or locks on the audio thread.
internal sealed class XAudioOutput : IEffectOutput
{
    private readonly AutoResetEvent wake;
    private readonly AudioBuffer[] ring = new AudioBuffer[IEffectOutput.Capacity];
    private readonly IXAudio2 engine;
    private readonly IXAudio2MasteringVoice master;
    private readonly IXAudio2SourceVoice voice;
    private volatile bool failed;
    private bool playing, disposed;
    private int next;

    public XAudioOutput(AutoResetEvent wake)
    {
        this.wake = wake;
        engine = XAudio2.XAudio2Create();
        try
        {
            engine.CriticalError += (_, _) => Fail();
            // Leave the endpoint unspecified so Windows follows speaker/headset
            // changes. A pet effect never opens a communications stream.
            master = engine.CreateMasteringVoice(category: AudioStreamCategory.SoundEffects);
            voice = engine.CreateSourceVoice(new WaveFormat(SoundMixer.Rate, 16, 1),
                VoiceFlags.NoPitch, enableCallbackEvents: true);
            voice.VoiceError += _ => Fail();
            voice.BufferEnd += _ => wake.Set();
            for (int i = 0; i < ring.Length; i++)
                ring[i] = new AudioBuffer(IEffectOutput.Frames * sizeof(short), BufferFlags.None);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Fail()
    {
        failed = true;
        wake.Set();
    }

    public int Pending => failed ? throw new IOException("Audio endpoint lost.") :
        (int)voice.StateNoSamplesPlayed.BuffersQueued;

    // Stop just the drained source. Restarting the engine between gestures
    // can put Bluetooth back through a device wake-up for each short sound.
    public void Suspend()
    {
        if (!playing) return;
        voice.Stop().CheckError();
        playing = false;
    }

    // The default endpoint stays warm until disposal. Delay the source start
    // until Submit has queued actual PCM, including on a cold open.
    public void Resume() { }

    public void Submit(ReadOnlySpan<short> samples, bool last)
    {
        if (samples.Length != IEffectOutput.Frames) throw new ArgumentException(nameof(samples));
        // The caller checks the FIFO has space before the oldest slot is reused.
        var buffer = ring[next];
        samples.CopyTo(buffer.AsSpan<short>());
        buffer.Flags = last ? BufferFlags.EndOfStream : BufferFlags.None;
        voice.SubmitSourceBuffer(buffer).CheckError();
        next = (next + 1) % ring.Length;
        if (!playing)
        {
            voice.Start().CheckError();
            playing = true;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        engine.StopEngine();
        voice?.DestroyVoice();
        voice?.Dispose();
        master?.DestroyVoice();
        master?.Dispose();
        engine.Dispose();
        foreach (var buffer in ring) buffer?.Dispose();
    }
}
