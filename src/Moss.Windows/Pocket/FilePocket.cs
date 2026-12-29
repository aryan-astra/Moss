namespace Moss.Windows;

// Session only. Keep the original Explorer path for shell operations, even
// when another spelling of the same path is dropped later.
internal sealed class FilePocket
{
    private static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars();
    private readonly OrderedDictionary<string, string> entries = new(StringComparer.OrdinalIgnoreCase);

    internal IReadOnlyList<string> Paths => entries.Values;
    internal int Count => entries.Count;

    internal int Add(IEnumerable<string> paths)
    {
        int added = 0;
        // A drive root is a valid copy destination, but has no name to transfer.
        foreach (string path in paths)
            if (PathKey(path) is { Length: > 3 } key && entries.TryAdd(key, path)) added++;
        return added;
    }

    internal bool Remove(string path) => PathKey(path) is { } key && entries.Remove(key);

    internal void Clear() => entries.Clear();

    // Explorer supplies absolute paths. Validate their spelling without
    // resolving short names, opening a file or probing a slow drive on drop.
    internal static string? PathKey(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        path = path.Replace('/', '\\');
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal)) path = path[4..];
        if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\')
            return null;
        if (path.Length == 3) return path;

        path = Path.TrimEndingDirectorySeparator(path);
        var tail = path.AsSpan(3);
        var parts = tail.Split('\\');
        while (parts.MoveNext())
        {
            var name = tail[parts.Current];
            if (name.IsEmpty || name[^1] is '.' or ' ' || name.IndexOfAny(InvalidNameChars) >= 0)
                return null;
        }
        return path;
    }
}
