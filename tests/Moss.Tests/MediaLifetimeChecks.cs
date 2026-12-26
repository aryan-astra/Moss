using Moss.Windows;
using Windows.Foundation;

public static class MediaLifetimeChecks
{
    public static void Run()
    {
        var metadata = new MediaMonitor.MetadataRefresh();
        Require(metadata.Due(0), "Did not read initial media tags");
        for (int i = 1; i < 30; i++)
            Require(!metadata.Due(i * 500), "Reacquired unchanged media properties");
        Require(metadata.Due(15000), "Missed-event fallback never refreshed");
        metadata.Invalidate();
        metadata.Invalidate();
        Require(metadata.Due(15500) && !metadata.Due(16000), "Metadata events were lost or repeated");

        var active = new MediaSnapshot(true, Source: "Player");
        Require(ReferenceEquals(active, new MediaLevels().Combine(active, 0, "", 1)),
            "Allocated a duplicate snapshot while the meter was silent");

        var ready = new Request(AsyncStatus.Completed);
        Require(MediaMonitor.Complete(ready, CancellationToken.None).GetAwaiter().GetResult() == 7 &&
            ready.Closed && !ready.Cancelled, "Completed native request was not released");

        var blocked = new Request(AsyncStatus.Started);
        try
        {
            MediaMonitor.Complete(blocked, CancellationToken.None, 0).GetAwaiter().GetResult();
            throw new Exception("Expected the native request to time out");
        }
        catch (TimeoutException) { }
        Require(blocked.Cancelled && !blocked.Closed, "Abandoned or prematurely closed a live WinRT request");
        blocked.FinishCancellation();
        Require(SpinWait.SpinUntil(() => blocked.Closed, 1000), "Cancelled WinRT request was not released");
    }

    private sealed class Request(AsyncStatus initial) : IAsyncOperation<int>
    {
        public uint Id => 1;
        public Exception ErrorCode => null!;
        public AsyncStatus Status { get; private set; } = initial;
        public AsyncOperationCompletedHandler<int> Completed { get; set; } = null!;
        public bool Cancelled { get; private set; }
        public volatile bool Closed;
        public void Cancel() => Cancelled = true;
        public void Close() => Closed = true;
        public int GetResults() => 7;

        public void FinishCancellation()
        {
            Status = AsyncStatus.Canceled;
            Completed(this, Status);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
