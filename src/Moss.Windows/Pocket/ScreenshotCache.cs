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
        if (!ScreenshotFolder.Local(session) || token.IsCancellationRequested) return null;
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
            if (created && !kept) Remove(path);
        }
    }

    internal void Release(string path)
    {
        lock (held)
        {
            if (!held.Remove(path, out var file)) return;
            file.Dispose();
            Remove(file.Name);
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
            if (!ScreenshotFolder.Local(root) || !Directory.Exists(root)) return;
            foreach (string dir in Directory.EnumerateDirectories(root).Take(64))
            {
                if (dir == session || !Guid.TryParseExact(Path.GetFileName(dir), "N", out _) ||
                    !ScreenshotFolder.Local(dir)) continue;
                foreach (string path in Directory.EnumerateFiles(dir, "Screenshot *.png").Take(MaxFiles))
                    if (IsTemporary(path)) Remove(path);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static void Remove(string path)
    {
        try
        {
            string dir = Path.GetDirectoryName(path)!;
            if (!ScreenshotFolder.Local(dir) || new FileInfo(path).LinkTarget != null) return;
            File.Delete(path);
            Directory.Delete(dir, recursive: false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
