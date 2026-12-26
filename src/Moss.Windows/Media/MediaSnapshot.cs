namespace Moss.Windows;

internal enum MediaAction { Previous, Toggle, Next }

// Immutable so only fully resolved metadata crosses onto the desktop loop.
internal sealed record MediaSnapshot(
    bool Playing = false, string Title = "", string Artist = "", string Source = "",
    bool CanPrevious = false, bool CanToggle = false, bool CanNext = false, float Level = 0);
