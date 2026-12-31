using System.Runtime.InteropServices;
using Windows.Foundation;
using Windows.Media.Control;
using Player = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Moss.Windows;

internal sealed class MediaMonitor : IDisposable
{
    private readonly object gate = new();
    private CancellationTokenSource? run;
    private MediaSnapshot current = new();
    private Player? target;
    private bool disposed, suppressed;

    public MediaSnapshot Current => Volatile.Read(ref current);

    public void SetSuppressed(bool value)
    {
        lock (gate)
        {
            if (suppressed == value) return;
            suppressed = value;
            if (!suppressed) Monitor.Pulse(gate);
        }
    }

    public void SetEnabled(bool enabled)
    {
        lock (gate)
        {
            if (disposed || enabled == (run != null)) return;
            if (!enabled)
            {
                Reset();
                return;
            }
            var owner = run = new CancellationTokenSource();
            // All Core Audio references are acquired, read and released by
            // this worker on one MTA thread, never by the window's timer.
            var thread = new Thread(() => Watch(owner)) { IsBackground = true, Name = "Moss media" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }
    }

    private void Watch(CancellationTokenSource owner)
    {
        try
        {
            while (!owner.IsCancellationRequested)
            {
                try { MonitorSessions(owner); }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    // WinRT and endpoint drivers can also map failures to
                    // ordinary CLR exceptions. Keep them off the UI thread.
                    lock (gate)
                    {
                        if (owner != run) return;
                        target = null;
                        Volatile.Write(ref current, new MediaSnapshot());
                    }
                    if (owner.Token.WaitHandle.WaitOne(3000)) return;
                }
            }
        }
        finally
        {
            lock (gate) owner.Dispose();
        }
    }

    private void MonitorSessions(CancellationTokenSource owner)
    {
        using var peaks = new AudioPeaks();
        using var media = new Transport();
        var levels = new MediaLevels();
        var selected = Selection.Empty;
        Task<Selection>? pending = null;
        long nextRefresh = 0;
        while (!owner.IsCancellationRequested)
        {
            long now = Environment.TickCount64;
            // An unresponsive player must not freeze the meters or desktop.
            if (pending is { IsCompleted: true })
            {
                selected = pending.GetAwaiter().GetResult();
                media.Observe(selected.Player);
                pending = null;
                nextRefresh = now + (selected.Player == null ? 850 : 460);
            }
            if (pending == null && now >= nextRefresh)
                pending = media.Refresh(selected, owner.Token);

            var (peak, source) = peaks.Read(now);
            var state = levels.Combine(selected.State, peak, source, now);
            lock (gate)
            {
                if (owner != run) return;
                target = state.HasControls ? selected.Player : null;
                if (state != current) Volatile.Write(ref current, state);
                int delay = PollDelay(Environment.TickCount64, peaks.SilentUntil, pending == null ? nextRefresh : null,
                    state, selected.State.Playing, suppressed);
                Monitor.Wait(gate, delay);
            }
        }
    }

    internal static int PollDelay(long now, long silentUntil, long? refreshAt,
        MediaSnapshot state, bool playerPlaying, bool suppressed)
    {
        int interval = state.Playing ? 54 : 120;
        // Check outstanding requests promptly, even if the endpoint is empty.
        if (refreshAt is not long next) return interval;
        // Do not skip decay frames or extend an audio-only playback hold.
        if (silentUntil != 0 && state.Level == 0 && state.Playing == playerPlaying)
        {
            // Skip whole ticks, retaining the original cadence of the more
            // expensive device enumerations and Windows transport requests.
            long remaining = Math.Min(silentUntil, next) - now;
            if (remaining <= 0) return 1;
            return (int)((remaining + interval - 1) / interval * interval);
        }
        // The tray and sound ducking still need playback while hidden. Only
        // the beat animation can slow down when a player confirms playback.
        if (suppressed && playerPlaying && next > now + interval) return interval * 2;
        return interval;
    }

    // Only this entry point, called by an explicit UI action, can control
    // playback. Never redirect a stale click to a different app or send keys.
    public void Execute(MediaAction action, MediaSnapshot displayed)
    {
        lock (gate)
        {
            if (run == null || target is not { } player || !Allows(current, action)) return;
            if (displayed.Session is not { } session || !Matches(current, displayed)) return;
            var token = run.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    if (token.IsCancellationRequested) return;
                    var info = player.GetPlaybackInfo();
                    if (info?.Controls is not { } controls) return;
                    // A browser can retain its session across tab changes.
                    // Re-read the selected app too, even between poll ticks.
                    var fresh = await Transport.Inspect(player, info, session, token);
                    if (!Matches(fresh.State, displayed)) return;
                    lock (gate)
                    {
                        if (token.IsCancellationRequested || target != player || !Matches(current, displayed)) return;
                    }
                    var request = action switch
                    {
                        MediaAction.Previous when controls.IsPreviousEnabled => player.TrySkipPreviousAsync(),
                        MediaAction.Next when controls.IsNextEnabled => player.TrySkipNextAsync(),
                        MediaAction.Toggle when displayed.Playing && controls.IsPauseEnabled => player.TryPauseAsync(),
                        MediaAction.Toggle when !displayed.Playing && controls.IsPlayEnabled => player.TryPlayAsync(),
                        MediaAction.Toggle when controls.IsPlayPauseToggleEnabled => player.TryTogglePlayPauseAsync(),
                        _ => null
                    };
                    if (request != null) await Complete(request, token);
                }
                catch (Exception e) when (Unavailable(e)) { } // Session disappeared or refused the request.
            });
        }
    }

    internal static bool Matches(MediaSnapshot observed, MediaSnapshot displayed) =>
        observed == displayed with { Level = observed.Level };

    internal static bool Allows(MediaSnapshot state, MediaAction action) => action switch
    {
        MediaAction.Previous => state.CanPrevious,
        MediaAction.Toggle => state.CanToggle,
        MediaAction.Next => state.CanNext,
        _ => false
    };

    private void Reset()
    {
        run?.Cancel();
        run = null;
        Monitor.Pulse(gate);
        target = null;
        Volatile.Write(ref current, new MediaSnapshot());
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            Reset();
        }
    }

    // WaitAsync alone abandons the waiter. Tell WinRT to cancel the native
    // operation as well, then release its resources once it is terminal.
    internal static async Task<T> Complete<T>(IAsyncOperation<T> operation, CancellationToken token,
        int timeoutMs = 2000)
    {
        var task = operation.AsTask();
        try { return await task.WaitAsync(TimeSpan.FromMilliseconds(timeoutMs), token).ConfigureAwait(false); }
        finally
        {
            if (task.IsCompleted) Close(operation);
            else
            {
                try { operation.Cancel(); }
                catch (Exception e) when (Unavailable(e)) { }
                _ = task.ContinueWith(static (done, state) =>
                {
                    _ = done.Exception;
                    Close((IAsyncInfo)state!);
                }, operation, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
        }
    }

    private static void Close(IAsyncInfo operation)
    {
        try { operation.Close(); }
        catch (Exception e) when (Unavailable(e)) { }
    }

    private sealed record Selection(Player? Player, MediaSnapshot State)
    {
        public static readonly Selection Empty = new(null, new());
    }

    private sealed class Transport : IDisposable
    {
        private Manager? manager;
        private Player? observed;
        private readonly MetadataRefresh metadata = new();

        // Only the monitor thread changes subscriptions. A late completion
        // after pause or shutdown cannot subscribe a retired monitor.
        public void Observe(Player? player)
        {
            if (player == observed) return;
            if (observed != null)
            {
                try { observed.MediaPropertiesChanged -= metadata.Changed; }
                catch (Exception e) when (Unavailable(e)) { }
                observed = null;
            }
            if (player == null) return;
            try
            {
                player.MediaPropertiesChanged += metadata.Changed;
                observed = player;
                // Recheck once to close the gap between first read and subscription.
                metadata.Invalidate();
            }
            catch (Exception e) when (Unavailable(e)) { } // Poll if events are unavailable.
        }

        public void Dispose() => Observe(null);

        public async Task<Selection> Refresh(Selection previous, CancellationToken token)
        {
            try
            {
                manager ??= await Complete(Manager.RequestAsync(), token, 3000);
                var player = manager.GetCurrentSession();
                var info = player?.GetPlaybackInfo();
                if (info?.PlaybackStatus != Status.Playing)
                {
                    // The Windows default can be paused while a browser tab
                    // or another player is actively presenting media.
                    foreach (var candidate in manager.GetSessions())
                    {
                        var alternative = candidate.GetPlaybackInfo();
                        if (alternative == null || alternative.PlaybackStatus == Status.Closed) continue;
                        if (alternative.PlaybackStatus != Status.Playing && info != null && info.PlaybackStatus != Status.Closed) continue;
                        player = candidate;
                        info = alternative;
                        if (info.PlaybackStatus == Status.Playing) break;
                    }
                }
                if (player == null || info == null || info.PlaybackStatus == Status.Closed) return Selection.Empty;
                // WinRT's projected equality compares the native session, even
                // if the same player is returned through a new managed wrapper.
                bool samePlayer = player == previous.Player;
                var session = previous.State.SessionFor(samePlayer);
                // Continue polling controls, but avoid reacquiring the native
                // media properties (which may include artwork) on each tick.
                if (samePlayer && player == observed && !metadata.Due(Environment.TickCount64))
                    return Describe(player, info, session, previous.State.Title, previous.State.Artist, previous.State.Source);
                return await Inspect(player, info, session, token);
            }
            catch (Exception e) when (Unavailable(e))
            {
                manager = null;
                return Selection.Empty;
            }
        }

        public static async Task<Selection> Inspect(Player player,
            GlobalSystemMediaTransportControlsSessionPlaybackInfo info, MediaSession session, CancellationToken token)
        {
            string title = "", artist = "";
            try
            {
                var tags = await Complete(player.TryGetMediaPropertiesAsync(), token);
                title = Clean(tags?.Title);
                artist = Clean(tags?.Artist);
                if (artist.Length == 0) artist = Clean(tags?.AlbumArtist);
            }
            catch (Exception e) when (Unavailable(e)) { } // Metadata can be withheld independently of transport.
            return Describe(player, info, session, title, artist, SourceName(player.SourceAppUserModelId));
        }

        private static Selection Describe(Player player, GlobalSystemMediaTransportControlsSessionPlaybackInfo info,
            MediaSession session, string title, string artist, string source)
        {
            var controls = info.Controls;
            bool playing = info.PlaybackStatus == Status.Playing;
            bool toggle = controls != null && (controls.IsPlayPauseToggleEnabled ||
                (playing ? controls.IsPauseEnabled : controls.IsPlayEnabled));
            return new(player, new(playing, title, artist, source,
                controls?.IsPreviousEnabled == true, toggle, controls?.IsNextEnabled == true) { Session = session });
        }
    }

    // Never retain the event sender, media properties or thumbnails. Changes
    // during an outstanding read are consumed by the following poll.
    internal sealed class MetadataRefresh
    {
        private int dirty = 1;
        private long fallbackAt;

        public void Changed(Player sender, MediaPropertiesChangedEventArgs args) => Invalidate();
        public void Invalidate() => Interlocked.Exchange(ref dirty, 1);

        public bool Due(long now)
        {
            if (Interlocked.Exchange(ref dirty, 0) == 0 && now < fallbackAt) return false;
            fallbackAt = now + 15000;
            return true;
        }
    }

    private static bool Unavailable(Exception e) =>
        e is COMException or UnauthorizedAccessException or InvalidOperationException or ArgumentException
            or OperationCanceledException or TimeoutException or NotSupportedException or InvalidCastException;

    internal static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        string value = text.Trim().Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        if (value.Length <= 240) return value;
        return value[..(char.IsHighSurrogate(value[239]) ? 239 : 240)];
    }

    internal static string SourceName(string? id)
    {
        string name = Path.GetFileName(Clean(id));
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        if (name.Contains('!')) name = name.Split('_', '!')[0].Split('.')[^1];
        return name.ToLowerInvariant() switch
        {
            "chrome" or "google.chrome" => "Chrome",
            "msedge" or "microsoftedge" => "Edge",
            "firefox" => "Firefox",
            "spotify" or "spotifymusic" => "Spotify",
            "zunemusic" or "wmplayer" => "Media Player",
            "vlc" => "VLC",
            _ => string.IsNullOrWhiteSpace(name) || Guid.TryParse(name, out _) ? "Windows audio" : name
        };
    }
}

internal sealed class MediaLevels
{
    private float level;
    private long audibleUntil, audibleSince, sampledAt;
    private bool sustained;
    private string audibleApp = "";

    public MediaSnapshot Combine(MediaSnapshot media, float peak, string source, long now)
    {
        // Fast attack, slower decay, and a short hold across pauses in speech.
        float input = float.IsFinite(peak) ? Math.Clamp(peak, 0, 1) : 0;
        float elapsed = Math.Max(0, now - sampledAt) / 1000f;
        sampledAt = now;
        level = Math.Max(MathF.Sqrt(input), level * MathF.Exp(-6.4f * elapsed));
        if (level < .005f) level = 0;
        if (media.Playing)
        {
            audibleUntil = 0;
            return media.Level == level ? media : media with { Level = level };
        }
        if (input > .002f)
        {
            // A notification should not put on headphones. When a player
            // explicitly paused, allow a little longer for its tail to end
            // before treating new peaks as another tab in the same app.
            if (now >= audibleUntil || source != audibleApp)
            {
                audibleSince = now;
                sustained = false;
            }
            audibleApp = source;
            audibleUntil = now + 580;
            sustained = now - audibleSince >= (source == media.Source ? 300 : 120);
        }
        if (now < audibleUntil && sustained)
            return new MediaSnapshot(true, Source: audibleApp, Level: level);
        return media;
    }
}
