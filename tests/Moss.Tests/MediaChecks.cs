using Moss.Windows;

public static class MediaChecks
{
    // No native player, playback command, or audio stream is needed here.
    public static void Run()
    {
        using var monitor = new MediaMonitor();
        Require(monitor.Current == new MediaSnapshot(), "Media must start off");
        monitor.SetEnabled(false);
        monitor.Dispose();
        monitor.SetEnabled(true);
        Require(monitor.Current == new MediaSnapshot(), "Disposed monitor restarted");

        Require(!AudioPeaks.Include(Environment.ProcessId, false), "Included Moss's own audio");
        Require(!AudioPeaks.Include(0, false) && !AudioPeaks.Include(1002, true), "Included system sound");
        Require(AudioPeaks.Include(Environment.ProcessId + 1, false), "Skipped external audio");
        Require(MediaMonitor.SourceName(@"C:\Apps\chrome.exe") == "Chrome", "Browser process source");
        Require(MediaMonitor.SourceName("Microsoft.ZuneMusic_123!Music") == "Media Player", "Packaged player source");
        Require(MediaMonitor.SourceName("msedge.exe") == "Edge", "Browser media source");
        Require(MediaMonitor.Clean("  Test\ntrack  ") == "Test track", "Multiline title");
        Require(MediaMonitor.Clean(new string('x', 239) + "🐾").Length == 239, "Split Unicode title");

        var paused = new MediaSnapshot(false, "Example", "Artist", "Player", true, true, false) { Session = new() };
        var playing = paused with { Playing = true };
        foreach (string placeholder in new[] { "", "Chrome", "Audio playing", "Site playing media", "A site is playing media.",
            "This site is playing media", "This tab is playing audio", "https://example.com", "example.com" })
        {
            var missing = new MediaSnapshot(true, placeholder, "Chrome", "Chrome");
            Require(!missing.HasPlayer && missing.DisplayTitle == "" && missing.DisplayArtist == "",
                $"Displayed a placeholder title: {placeholder}");
            Require((missing with { CanToggle = true }).HasPlayer, "Missing metadata hid real controls");
        }
        Require(playing.DisplayTitle == "Example" && playing.DisplayArtist == "Artist", "Lost genuine music tags");
        Require((playing with { Artist = "Player" }).DisplayArtist == "", "Used app name as byline");
        Require(new MediaSnapshot(true, "This Site Is Playing Media Again").HasPlayer, "Filtered a real title");
        Require(new MediaSnapshot(true, "Mr. Brightside").HasPlayer, "Filtered a title containing punctuation");
        Require(MediaMonitor.Matches(playing, playing with { Level = .76f }), "Meter changes blocked a valid click");
        foreach (string title in new[] { "", "Same song" })
        {
            var first = playing with { Source = "Chrome", Title = title, Artist = "" };
            var refreshed = first with { Session = first.SessionFor(samePlayer: true), Level = .47f };
            var other = first with { Session = first.SessionFor(samePlayer: false) };
            var reselected = first with { Session = other.SessionFor(samePlayer: false) };
            Require(MediaMonitor.Matches(first, refreshed), "Polling the same session invalidated the menu");
            Require(first != other && !MediaMonitor.Matches(first, other), "A stale click could control a different tab");
            Require(!MediaMonitor.Matches(first, reselected), "Reselecting a player revived a stale click");
            Require(!MediaMonitor.Matches(first, refreshed with { Title = "Changed" }), "Session identity bypassed tag validation");
        }
        foreach (var changed in new[]
        {
            paused, playing with { Artist = "" }, playing with { Title = "Changed" },
            playing with { Source = "Browser" }, playing with { CanNext = true },
            playing with { CanPrevious = false }, playing with { CanToggle = false }
        })
            Require(!MediaMonitor.Matches(playing, changed), "Accepted stale transport state");
        Require(MediaMonitor.Allows(paused, MediaAction.Previous) && MediaMonitor.Allows(paused, MediaAction.Toggle)
            && !MediaMonitor.Allows(paused, MediaAction.Next) && !MediaMonitor.Allows(paused, (MediaAction)99),
            "Ignored player capabilities");

        var meter = new MediaLevels();
        Require(meter.Combine(paused, 0, "", 1) == paused, "Lost paused playback controls");
        Require(meter.Combine(paused, .25f, "Chrome", 100) == paused, "A notification put on headphones");
        Require(meter.Combine(paused, 0, "", 170) == paused, "A single peak revived an unrelated session");
        var fallback = meter.Combine(paused, .25f, "Chrome", 260);
        Require(fallback == new MediaSnapshot(true, Source: "Chrome", Level: .5f), "Browser inherited another player's controls or tags");
        Require(!Enum.GetValues<MediaAction>().Any(a => MediaMonitor.Allows(fallback, a)), "Audio-only source can control a player");
        var held = meter.Combine(paused, 0, "", 310);
        Require(held.Playing && held.Level is > 0 and < .5f, "Abrupt drop between peaks");
        Require(meter.Combine(paused, 0, "", 850) == paused, "Retained stale audio-only source");
        Require(meter.Combine(playing, 4, "Chrome", 900) == playing with { Level = 1 }, "Lost transport metadata");
        Require(meter.Combine(playing, float.NaN, "", 1000).Level is >= 0 and <= 1, "Invalid meter level");
        Require(meter.Combine(paused, .35f, "Player", 1100) == paused, "Overrode explicit pause with residual audio");
        Require(meter.Combine(paused, 0, "", 1420) == paused, "A single peak revived paused playback");
        var otherTab = meter.Combine(paused, .23f, "Player", 1460);
        Require(otherTab.Playing && otherTab.Title == "" && !otherTab.CanToggle, "Missed audio in another tab");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
