using System.Drawing.Imaging;
using System.Security.Cryptography;

namespace Moss.Windows;

internal sealed class ScreenshotCollector : IDisposable
{
    readonly Action<string> ready;
    readonly Func<string?> folder;
    readonly Func<Action<uint>, IDisposable> subscribe;
    readonly Func<uint, Bitmap?> read;
    readonly ScreenshotCache cache;
    readonly SemaphoreSlim saved = new(1), snips = new(1);
    readonly List<(long At, string Pixels, bool Snip)> recent = [];
    FileSystemWatcher? watcher;
    IDisposable? clipboard;
    WindowsFormsSynchronizationContext? ui;
    CancellationTokenSource? listening;
    int pending;
    bool cleaned, disposed;

    internal ScreenshotCollector(Action<string> ready) : this(ready, ScreenshotFolder.Resolve,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moss", "PocketSnips"),
        callback => new ScreenshotClipboard(callback), ScreenshotClipboard.Read) { }

    internal ScreenshotCollector(Action<string> ready, Func<string?> folder, string root,
        Func<Action<uint>, IDisposable> subscribe, Func<uint, Bitmap?> read)
    {
        this.ready = ready;
        this.folder = folder;
        this.subscribe = subscribe;
        this.read = read;
        cache = new(root);
    }

    internal static bool IsTemporary(string path) => ScreenshotCache.IsTemporary(path);
    internal void Release(string path) => cache.Release(path);

    internal void SetEnabled(bool enabled)
    {
        if (disposed) return;
        // An earlier session may have ended during a transfer. Clean only
        // our private cache even if the startup preference is now off.
        if (!cleaned)
        {
            cleaned = true;
            _ = Task.Run(cache.CleanAbandoned);
        }
        if (enabled == (listening != null)) return;
        if (!enabled)
        {
            listening!.Cancel();
            listening.Dispose();
            listening = null;
            watcher?.Dispose();
            watcher = null;
            clipboard?.Dispose();
            clipboard = null;
            lock (recent) recent.Clear();
            return;
        }

        ui ??= SynchronizationContext.Current as WindowsFormsSynchronizationContext ??
            new WindowsFormsSynchronizationContext();
        DateTime since = ScreenshotFolder.StartTime();
        listening = new();
        var token = listening.Token;

        void Queue(string? path, uint sequence)
        {
            if (Interlocked.Increment(ref pending) > 16 || token.IsCancellationRequested)
            {
                Interlocked.Decrement(ref pending);
                return;
            }
            long at = Environment.TickCount64;
            _ = Task.Run(async () =>
            {
                string? item = null;
                bool posted = false;
                try
                {
                    item = await Collect(path, sequence, since, at, token);
                    if (item == null) return;
                    ui.Post(_ =>
                    {
                        Interlocked.Decrement(ref pending);
                        if (token.IsCancellationRequested) Release(item);
                        else ready(item);
                    }, null);
                    posted = true;
                }
                catch (Exception) { } // Malformed images, inaccessible sources, shutdown.
                finally
                {
                    if (!posted)
                    {
                        if (item != null) Release(item);
                        Interlocked.Decrement(ref pending);
                    }
                }
            });
        }

        // Each source is optional. An unavailable folder must not inhibit snips.
        try { watcher = ScreenshotFolder.Watch(folder(), since, path => Queue(path, 0)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        try { clipboard = subscribe(sequence => Queue(null, sequence)); }
        catch (System.ComponentModel.Win32Exception) { }
    }

    async Task<string?> Collect(string? path, uint sequence, DateTime since, long at, CancellationToken token)
    {
        // Serialize decoding within each source. A locked file cannot keep a
        // fresh clipboard notification waiting behind it.
        var lane = path == null ? snips : saved;
        foreach (int delay in new[] { 0, 50, 100, 200, 400, 800 })
        {
            await Task.Delay(delay, token);
            await lane.WaitAsync(token);
            string pixels;
            string? item;
            try
            {
                using var stream = path == null ? null : ScreenshotFolder.Open(path, since);
                using var image = path == null ? read(sequence) : stream == null ? null : new Bitmap(stream);
                if (image == null) return null;
                pixels = Fingerprint(image);
                if (path != null) return Paired(at, pixels, false, token) ? null : path;
                if (Paired(at, pixels, true, token, remember: false)) return null;
                item = cache.Save(image, token);
                if (item == null) return null;
            }
            catch (IOException) { continue; } // A writer or the clipboard still owns the data.
            finally { lane.Release(); }

            // Snipping Tool often posts both events. While we give the saved
            // original priority, keep only the bounded cache entry and digest.
            // The next clipboard bitmap may be replaced at any moment.
            try
            {
                await Task.Delay(800, token);
                if (!Paired(at, pixels, true, token)) return item;
            }
            catch (OperationCanceledException) { }
            Release(item);
            return null;
        }
        return null;
    }

    bool Paired(long at, string pixels, bool snip, CancellationToken token, bool remember = true)
    {
        lock (recent)
        {
            if (token.IsCancellationRequested) return true;
            recent.RemoveAll(item => at - item.At > 5000);
            int other = recent.FindIndex(item => item.Snip != snip &&
                Math.Abs(at - item.At) <= 5000 && item.Pixels == pixels);
            if (other >= 0) { recent.RemoveAt(other); return true; }
            if (remember)
            {
                if (recent.Count >= 16) recent.RemoveAt(0);
                recent.Add((at, pixels, snip));
            }
            return false;
        }
    }

    // Compare visible RGB pixels, ignoring encoder settings, row padding and
    // the unused alpha channel in Windows bitmaps. Keep only a short-lived digest.
    static unsafe string Fingerprint(Bitmap image)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int width = image.Width, height = image.Height;
        // GDI+ may allocate a 24-bit copy for the entire locked rectangle.
        // Convert at most 1 MiB at a time, even on a multi-monitor desktop.
        int rows = 1024 * 1024 / ((width * 3 + 3) & ~3);
        for (int top = 0; top < height; top += rows)
        {
            var rect = new Rectangle(0, top, width, Math.Min(rows, height - top));
            var bits = image.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                for (int y = 0; y < bits.Height; y++)
                    hash.AppendData(new ReadOnlySpan<byte>((byte*)bits.Scan0 + y * bits.Stride, width * 3));
            }
            finally { image.UnlockBits(bits); }
        }
        return $"{width}x{height} {Convert.ToHexString(hash.GetHashAndReset())}";
    }

    internal void Clear()
    {
        bool restart = listening != null;
        if (restart) SetEnabled(false);
        cache.Clear();
        if (restart) SetEnabled(true);
    }

    public void Dispose()
    {
        if (listening != null) SetEnabled(false);
        disposed = true;
        cache.Clear();
    }
}
