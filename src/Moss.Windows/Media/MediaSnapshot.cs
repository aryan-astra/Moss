namespace Moss.Windows;

internal enum MediaAction { Previous, Toggle, Next }

// An opaque identity for one uninterrupted selection. No native object,
// pointer, process ID or other information about the player reaches the UI.
internal sealed class MediaSession { }

// Immutable so only fully resolved metadata crosses onto the desktop loop.
internal sealed record MediaSnapshot(
    bool Playing = false, string Title = "", string Artist = "", string Source = "",
    bool CanPrevious = false, bool CanToggle = false, bool CanNext = false, float Level = 0)
{
    internal MediaSession? Session { get; init; }
    internal MediaSession SessionFor(bool samePlayer) => samePlayer && Session != null ? Session : new();

    // Keep raw tags for transport validation, even when a browser supplied a
    // generic status line instead of identifying a track.
    private static readonly HashSet<string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Audio playing", "Playing media", "Playback paused", "Desktop audio", "Windows audio",
        "Site playing media", "Site is playing media", "A site is playing media", "This site is playing media",
        "This tab is playing media", "This tab is playing audio", "This site is playing audio"
    };

    public bool HasControls => CanPrevious || CanToggle || CanNext;
    public bool HasPlayer => HasControls || DisplayTitle.Length != 0;
    public string DisplayTitle => Tag(Title);
    public string DisplayArtist => DisplayTitle.Length == 0 || Artist.Equals(Title, StringComparison.OrdinalIgnoreCase)
        ? "" : Tag(Artist);

    private string Tag(string value)
    {
        value = value.Trim();
        if (value.Length == 0 || value.Equals(Source, StringComparison.OrdinalIgnoreCase) ||
            Placeholders.Contains(value.TrimEnd('.')) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return "";
        // Bare hostnames are also common on browser sessions with hidden tags.
        if (value.Contains('.') && !value.Contains(' ') &&
            (value.EndsWith(".com", StringComparison.OrdinalIgnoreCase) ||
             value.EndsWith(".org", StringComparison.OrdinalIgnoreCase) ||
             value.EndsWith(".net", StringComparison.OrdinalIgnoreCase) ||
             value.StartsWith("www.", StringComparison.OrdinalIgnoreCase))) return "";
        return value;
    }
}
