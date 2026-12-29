using System.Drawing.Imaging;
using System.Globalization;

namespace Moss.Windows;

// Saved screenshots never come here. A read handle protects each private
// PNG from replacement while still allowing Explorer and Share to read it.
internal sealed class ScreenshotCache(string root)
{
    const int MaxFiles = 24;
    const long MaxTotal = 128L * 1024 * 1024;
    const string TimeFormat = "yyyy-MM-dd HHmmss-fff";
    readonly string session = Path.Combine(root, Guid.NewGuid().ToString("N"));
    readonly Dictionary<string, FileStream> held = new(StringComparer.OrdinalIgnoreCase);

    internal static bool IsTemporary(string path)
    {
        string? folder = Path.GetDirectoryName(path);
        string? id = Path.GetFileName(folder);
        return Guid.TryParseExact(id, "N", out _) &&
            Path.GetFileName(Path.GetDirectoryName(folder)) == "PocketSnips" &&
            DateTime.TryParseExact(Path.GetFileName(path), $"'Screenshot '{TimeFormat}'-{id[..8]}.png'",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }

    internal string? Save(Bitmap image, CancellationToken token)
    {
        if (!ScreenshotFolder.Local(session, allowCloud: false) || token.IsCancellationRequested) return null;
        long remaining;
        lock (held)
        {
            if (held.Count >= MaxFiles) return null;
            remaining = MaxTotal - held.Values.Sum(file => file.Length);
        }
        if (remaining <= 0) return null;
        Directory.CreateDirectory(session);
        string time = DateTime.Now.ToString(TimeFormat, CultureInfo.InvariantCulture);
        string path = Path.Combine(session, $"Screenshot {time}-{Path.GetFileName(session)[..8]}.png");
        bool created = false, kept = false;
        try
        {
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                image.Save(output, ImageFormat.Png);
                if (output.Length > Math.Min(remaining, ScreenshotFolder.MaxBytes)) return null;
            }
            lock (held)
            {
                if (token.IsCancellationRequested) return null;
                held.Add(path, File.OpenRead(path));
                kept = true;
            }
            return path;
        }
        finally
        {
            if (created && !kept) _ = RemoveAsync(path);
        }
    }

    internal void Release(string path)
    {
        lock (held)
        {
            if (!held.Remove(path, out var file)) return;
            file.Dispose();
            _ = RemoveAsync(file.Name);
        }
    }

    internal void Clear()
    {
        lock (held)
            foreach (string path in held.Keys.ToArray()) Release(path);
    }

    // Recover after a crash or a sharing violation. Look only under Moss's
    // own cache, never enumerate a Pictures or Screenshots folder. A live
    // session denies deletion. Never follow links or recursively delete.
    internal void CleanAbandoned()
    {
        try
        {
            if (!ScreenshotFolder.Local(root, allowCloud: false) || !Directory.Exists(root)) return;
            foreach (string dir in Directory.EnumerateDirectories(root).Take(64))
            {
                if (dir == session || !Guid.TryParseExact(Path.GetFileName(dir), "N", out _) ||
                    !ScreenshotFolder.Local(dir, allowCloud: false)) continue;
                foreach (string path in Directory.EnumerateFiles(dir, "Screenshot *.png").Take(MaxFiles))
                    if (IsTemporary(path)) TryRemove(path);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static async Task RemoveAsync(string path)
    {
        // A share target can still be finishing a read after it is dismissed.
        if (TryRemove(path)) return;
        foreach (int delay in new[] { 200, 500, 1200, 3000 })
        {
            await Task.Delay(delay).ConfigureAwait(false);
            if (TryRemove(path)) return;
        }
    }

    static bool TryRemove(string path)
    {
        string dir = Path.GetDirectoryName(path)!;
        try
        {
            if (!ScreenshotFolder.Local(dir, allowCloud: false) || new FileInfo(path).LinkTarget != null) return true;
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        try { Directory.Delete(dir, recursive: false); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return true;
    }
}
