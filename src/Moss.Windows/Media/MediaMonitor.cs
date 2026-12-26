using System.Runtime.InteropServices;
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
    private bool disposed;

    public MediaSnapshot Current => Volatile.Read(ref current);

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
        var media = new Transport();
        var levels = new MediaLevels();
        var selected = new Selection(null, new());
        Task<Selection>? pending = null;
        long nextRefresh = 0;
        while (!owner.IsCancellationRequested)
        {
            long now = Environment.TickCount64;
            // An unresponsive player must not freeze the meters or desktop.
            if (pending is { IsCompleted: true })
            {
                selected = pending.GetAwaiter().GetResult();
                pending = null;
                nextRefresh = now + (selected.Player == null ? 850 : 460);
            }
            if (pending == null && now >= nextRefresh)
                pending = media.Refresh(owner.Token);

            var (peak, source) = peaks.Read(now);
            var state = levels.Combine(selected.State, peak, source, now);
            lock (gate)
            {
                if (owner != run) return;
                target = state.CanPrevious || state.CanToggle || state.CanNext ? selected.Player : null;
                if (state != current) Volatile.Write(ref current, state);
            }
            if (owner.Token.WaitHandle.WaitOne(state.Playing ? 54 : 120)) break;
        }
    }

    // Only this entry point, called by an explicit UI action, can control
    // playback. Never redirect a stale click to a different app or send keys.
    public void Execute(MediaAction action) => Execute(action, null);

    public void Execute(MediaAction action, MediaSnapshot? expected)
    {
        lock (gate)
        {
            if (run == null || target is not { } player || !Allows(current, action)) return;
            var displayed = expected ?? current;
            if (!Matches(current, displayed)) return;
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
                    var fresh = await Transport.Inspect(player, info, token);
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
                    if (request != null) await request.AsTask().WaitAsync(TimeSpan.FromSeconds(2), token);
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

    private sealed record Selection(Player? Player, MediaSnapshot State);

    private sealed class Transport
    {
        private Manager? manager;

        public async Task<Selection> Refresh(CancellationToken token)
        {
            try
            {
                manager ??= await Manager.RequestAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3), token);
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
                if (player == null || info == null || info.PlaybackStatus == Status.Closed) return new(null, new());
                return await Inspect(player, info, token);
            }
            catch (Exception e) when (Unavailable(e))
            {
                manager = null;
                return new(null, new());
            }
        }

        public static async Task<Selection> Inspect(Player player,
            GlobalSystemMediaTransportControlsSessionPlaybackInfo info, CancellationToken token)
        {
            var controls = info.Controls;
            bool playing = info.PlaybackStatus == Status.Playing;
            bool toggle = controls != null && (controls.IsPlayPauseToggleEnabled ||
                (playing ? controls.IsPauseEnabled : controls.IsPlayEnabled));
            string title = "", artist = "";
            try
            {
                var tags = await player.TryGetMediaPropertiesAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2), token);
                title = Clean(tags?.Title);
                artist = Clean(tags?.Artist);
            }
            catch (Exception e) when (Unavailable(e)) { } // Metadata can be withheld independently of transport.
            return new(player, new(playing, title, artist, SourceName(player.SourceAppUserModelId),
                controls?.IsPreviousEnabled == true, toggle, controls?.IsNextEnabled == true));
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
    private long audibleUntil, pausedPeakAt = -1;
    private bool secondStream;
    private string audibleApp = "";

    public MediaSnapshot Combine(MediaSnapshot media, float peak, string source, long now)
    {
        // Fast attack, slower decay, and a short hold across pauses in speech.
        float input = float.IsFinite(peak) ? Math.Clamp(peak, 0, 1) : 0;
        if (media.Playing || audibleApp != media.Source || now >= audibleUntil)
        {
            pausedPeakAt = -1;
            secondStream = false;
        }
        if (input > .002f)
        {
            audibleApp = source;
            audibleUntil = now + 580;
            // A different tab can keep playing after the browser's selected
            // transport pauses. Require sustained peaks to ignore its tail.
            if (!media.Playing && source == media.Source)
            {
                if (pausedPeakAt < 0) pausedPeakAt = now;
                secondStream = now - pausedPeakAt >= 300;
            }
        }
        level = Math.Max(MathF.Sqrt(input), level * .71f);
        if (level < .005f) level = 0;
        if (media.Playing) return media with { Level = level };
        if (now < audibleUntil && (audibleApp != media.Source || secondStream))
            return new MediaSnapshot(true, Source: audibleApp, Level: level);
        return media;
    }
}
