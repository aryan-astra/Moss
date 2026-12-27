namespace Moss.Core;

internal interface IEffectOutput : IDisposable
{
    const int Frames = SoundMixer.Rate / 100;
    const int Capacity = 4;
    int Pending { get; }
    // Callback-driven outputs signal the worker. Queue-based backends can
    // request an earlier size check while there is audio left to play.
    int MaxWaitMs => 500;
    void Suspend();
    void Resume();
    void Submit(ReadOnlySpan<short> samples, bool last);
}
