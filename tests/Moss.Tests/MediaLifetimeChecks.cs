using Moss.Windows;
using Windows.Foundation;
using Windows.Media;
using Windows.Media.Control;
using Windows.Media.Playback;

public static class MediaLifetimeChecks
{
    // Opt-in integration check. Register only our own synthetic metadata.
    // Never load media, change volume, or send controls to another app.
    public static async Task SystemSession()
    {
        var sessions = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        using var monitor = new MediaMonitor();
        monitor.SetEnabled(true);
        await Task.Delay(800);
        if (monitor.Current.Playing || sessions.GetSessions().Count != 0)
        {
            Console.WriteLine("Skipped the Windows session check because another player is present.");
            return;
        }
        using var player = new MediaPlayer();
        player.CommandManager.IsEnabled = false;
        var controls = player.SystemMediaTransportControls;
        var info = controls.DisplayUpdater;
        const string title = "A morning walk · Studio test";
        const string artist = "Moss media check";
        const string generic = "A site is playing media";
        try
        {
            controls.IsEnabled = controls.IsPlayEnabled = controls.IsPauseEnabled = true;
            info.Type = MediaPlaybackType.Music;
            info.MusicProperties.Title = title;
            info.MusicProperties.Artist = artist;
            info.Update();
            controls.PlaybackStatus = MediaPlaybackStatus.Playing;
            var track = await Observe(m => m.Playing && m.DisplayTitle == title && m.DisplayArtist == artist && m.CanToggle,
                "Moss did not resolve the Windows test session");
            var listener = new Listening();
            listener.Update(track, default, default, default, default, 1, 0, .033f, false);
            Require(listener.Wearing && !listener.Open, "Starting a track did not quietly put on headphones");
            info.MusicProperties.Title = generic;
            info.Update();
            await Observe(m => m.Playing && m.Title == generic && m.DisplayTitle == "" && m.DisplayArtist == "",
                "Windows placeholder metadata was not filtered");
            controls.PlaybackStatus = MediaPlaybackStatus.Paused;
            var paused = await Observe(m => !m.Playing && m.Title == generic, "Moss missed a Windows pause");
            listener.Update(paused, default, default, default, default, 1, 9, .033f, false);
            Require(!listener.Wearing, "The paused session did not release the headphones");
        }
        finally
        {
            controls.PlaybackStatus = MediaPlaybackStatus.Closed;
            info.ClearAll();
            controls.IsEnabled = false;
        }
        Console.WriteLine("Windows media session, metadata changes, headphones and pause passed.");

        async Task<MediaSnapshot> Observe(Func<MediaSnapshot, bool> ready, string error)
        {
            for (int i = 0; i < 80; i++)
            {
                var state = monitor.Current;
                if (ready(state)) return state;
                await Task.Delay(125);
            }
            throw new Exception(error);
        }
    }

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
