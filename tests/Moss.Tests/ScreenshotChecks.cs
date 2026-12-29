using System.Drawing.Imaging;
using Moss.Windows;

internal static class ScreenshotChecks
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("Pocket screenshots: " + message);
    }

    static void Until(Func<bool> done)
    {
        long end = Environment.TickCount64 + 5000;
        while (!done() && Environment.TickCount64 < end)
        {
            Application.DoEvents();
            Thread.Sleep(8);
        }
        Check(done(), "timed out waiting for a synthetic capture");
    }

    static Bitmap ImageOf(Color color, int width = 37, int height = 19)
    {
        var image = new Bitmap(width, height);
        using var surface = Graphics.FromImage(image);
        surface.Clear(color);
        surface.DrawLine(Pens.Black, width - 10, height - 1, width - 1, height - 1);
        return image;
    }

    public static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("Moss-ScreenshotChecks-");
        try
        {
            string package = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "WindowsApps", "Microsoft.ScreenSketch_11.1234.0.0_x64__8wekyb3d8bbwe", "SnippingTool", "SnippingTool.exe");
            Check(ScreenshotClipboard.IsSnippingTool(package) &&
                ScreenshotClipboard.IsSnippingTool(Path.Combine(Environment.SystemDirectory, "SnippingTool.exe")) &&
                !ScreenshotClipboard.IsSnippingTool(Path.Combine(temp.FullName, "SnippingTool.exe")) &&
                !ScreenshotClipboard.IsSnippingTool(package.Replace("8wekyb3d8bbwe", "anotherVendor")) &&
                !ScreenshotClipboard.IsSnippingTool(Path.Combine(Environment.SystemDirectory, "mspaint.exe")),
                "unknown bitmap sources must fail closed");
            Check(!ScreenshotFolder.Fits(-1, 1) && !ScreenshotFolder.Fits(32768, 32768) &&
                ScreenshotFolder.Fits(3840, 2160) && !ScreenshotFolder.Local(@"\\server\Screenshots"),
                "invalid, oversize, or network inputs");

            Exercise(temp.FullName);
            FirstWrite(temp.FullName);
            CacheChecks(temp.FullName);
            WithoutCache(temp.FullName);
            RapidSnips(temp.FullName);
            SplitWrite(temp.FullName);
        }
        finally { temp.Delete(recursive: true); }
    }

    static void FirstWrite(string root)
    {
        string folder = Path.Combine(root, "FirstWrite");
        string first = Path.Combine(folder, "Screenshot 1.png");
        string next = Path.Combine(folder, "Screenshot 2.png");
        var received = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var image = ImageOf(Color.Plum);
        using var encoded = new MemoryStream();
        image.Save(encoded, ImageFormat.Png);
        byte[] png = encoded.ToArray();
        using var watcher = ScreenshotFolder.Watch(folder, ScreenshotFolder.StartTime(), received.Enqueue)!;
        Check(!watcher.IncludeSubdirectories && watcher.Filter == "FirstWrite",
            "a missing Screenshots directory exposed unrelated image names");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(first, png);
        Until(() => !received.IsEmpty);
        Check(!watcher.IncludeSubdirectories && watcher.Path == folder, "the watcher stayed on Pictures");
        File.WriteAllBytes(next, png);
        Until(() => received.Contains(next));
        Check(received.SequenceEqual([first, next]), "first save was missed or delivered twice");
    }

    static void RapidSnips(string root)
    {
        Action<uint>? emit = null;
        uint current = 0, read = 0;
        var received = new List<string>();
        using var collector = new ScreenshotCollector(received.Add, () => null, Path.Combine(root, "PocketSnips"),
            callback =>
            {
                emit = callback;
                return new Subscription(() => emit = null);
            }, sequence =>
            {
                if (sequence != Volatile.Read(ref current)) return null;
                Volatile.Write(ref read, sequence);
                return ImageOf(Color.FromArgb((int)sequence, 60, 90));
            });
        collector.SetEnabled(true);
        void Snip(uint sequence)
        {
            Volatile.Write(ref current, sequence);
            emit!(sequence);
        }
        Snip(1);
        Until(() => Volatile.Read(ref read) == 1);
        Snip(2);
        // The second snip must be copied before the next one replaces it,
        // even when the first is still waiting to pair with an autosave.
        SpinWait.SpinUntil(() => Volatile.Read(ref read) == 2, 550);
        Snip(3);
        Until(() => Volatile.Read(ref read) == 3);
        Until(() => received.Count == 3);
        var colors = received.Select(path =>
        {
            using var png = new Bitmap(path);
            return png.GetPixel(0, 0).R;
        }).Order();
        Check(colors.SequenceEqual((byte[])[1, 2, 3]), "a quick snip replaced an earlier one");
    }

    static void SplitWrite(string root)
    {
        string folder = Directory.CreateDirectory(Path.Combine(root, "Split")).FullName;
        string partial = Path.Combine(folder, "first.png"), next = Path.Combine(folder, "second.png");
        var received = new List<string>();
        using var collector = new ScreenshotCollector(received.Add, () => folder, Path.Combine(root, "PocketSnips"),
            _ => new Subscription(() => { }), _ => null);
        collector.SetEnabled(true);
        using var image = ImageOf(Color.PapayaWhip);
        using var bytes = new MemoryStream();
        image.Save(bytes, ImageFormat.Png);
        byte[] png = bytes.ToArray();
        File.WriteAllBytes(partial, png.AsSpan(..^12));
        Thread.Sleep(90); // A valid PNG header and image data, missing only IEND.
        File.WriteAllBytes(next, png);
        Until(() => received.Count > 0);
        Check(received.SequenceEqual([next]), "an incomplete PNG blocked a following capture");
        using (var writer = File.Open(partial, FileMode.Append)) writer.Write(png.AsSpan(^12..));
        Until(() => received.Count == 2);
        Check(received[1] == partial, "a PNG finished in a second write was lost");
    }

    static void WithoutCache(string root)
    {
        string folder = Directory.CreateDirectory(Path.Combine(root, "Saved")).FullName;
        string original = Path.Combine(folder, "original.png");
        string? received = null;
        Action<uint>? emit = null;
        int seen = 0;
        using var collector = new ScreenshotCollector(path => received = path, () => folder,
            "unavailable-relative-path", callback =>
            {
                emit = callback;
                return new Subscription(() => emit = null);
            }, sequence =>
            {
                Volatile.Write(ref seen, (int)sequence);
                return sequence == 1 ? ImageOf(Color.RoyalBlue) : null;
            });
        collector.SetEnabled(true);
        emit!(1);
        Until(() => Volatile.Read(ref seen) == 1);
        emit(2); // Processing this event means the first cache write has finished.
        Until(() => Volatile.Read(ref seen) == 2);
        using var image = ImageOf(Color.RoyalBlue);
        image.Save(original, ImageFormat.Png);
        Until(() => received != null);
        Check(received == original, "an unavailable clipboard cache hid a late original");
    }

    static void CacheChecks(string root)
    {
        string folder = Path.Combine(root, "PocketSnips");
        var cache = new ScreenshotCache(folder);
        using var image = ImageOf(Color.Teal);
        string active = cache.Save(image, default)!;
        string dir = Path.GetDirectoryName(active)!;
        string unrelated = Path.Combine(dir, "Screenshot original.png");
        image.Save(unrelated, ImageFormat.Png);
        string abandoned = Path.Combine(dir, $"Screenshot 2001-01-01 000000-000-{Path.GetFileName(dir)[..8]}.png");
        File.Copy(active, abandoned);
        using var disabled = new ScreenshotCollector(_ => throw new Exception("unexpected capture"),
            () => throw new Exception("unexpected folder access"), folder,
            _ => throw new Exception("unexpected listener"), _ => throw new Exception("unexpected read"));
        disabled.SetEnabled(false);
        Until(() => !File.Exists(abandoned));
        Check(File.Exists(active) && !File.Exists(abandoned) && File.Exists(unrelated),
            "abandoned cache cleanup crossed session or ownership boundaries");
        using (var reader = File.OpenRead(active))
        {
            cache.Clear();
            Check(File.Exists(active), "in-progress reader was disturbed");
        }
        Until(() => !File.Exists(active));
        Check(File.Exists(unrelated), "clearing a snip removed another file");
    }

    // The source below is entirely synthetic. Never inspect the real clipboard
    // or resolve the user's Screenshots folder while running these checks.
    static void Exercise(string root)
    {
        string folder = Path.Combine(root, "Redirected");
        string cache = Path.Combine(root, "PocketSnips");
        string first = Path.Combine(folder, "Bildschirmfoto (1).PNG");
        Directory.CreateDirectory(folder);
        string old = Path.Combine(folder, "old.png");
        // Odd row stride, multiple RGB strips and a distinct final scanline.
        using var image = ImageOf(Color.Green, 1025, 370);
        image.Save(old, ImageFormat.Png);
        File.SetCreationTimeUtc(old, DateTime.UtcNow.AddHours(-1));
        var received = new List<string>();
        int ui = Environment.CurrentManagedThreadId, attempts = 0;
        bool wrongThread = false;
        Action<uint>? emit = null;
        using var collector = new ScreenshotCollector(path =>
        {
            wrongThread |= Environment.CurrentManagedThreadId != ui;
            received.Add(path);
        }, () => folder, cache, callback =>
        {
            emit = callback;
            return new Subscription(() => emit = null);
        }, sequence =>
        {
            if (sequence == 2 && Interlocked.Increment(ref attempts) < 3) throw new IOException();
            return sequence == 1 ? ImageOf(Color.Green, 1025, 370) : ImageOf(Color.Orange);
        });
        Check(emit == null, "construction started monitoring");
        collector.SetEnabled(true);
        var initial = emit!;
        collector.SetEnabled(true);
        Check(initial != null && initial == emit, "enable is not idempotent");
        File.Move(old, Path.Combine(folder, "renamed.png"));
        image.Save(Path.Combine(root, "unrelated.png"), ImageFormat.Png);
        File.WriteAllText(Path.Combine(folder, "text.png"), "not an image");
        File.WriteAllText(Path.Combine(folder, "ignore.txt"), "not an image");
        using (var locked = File.Open(first, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            emit!(1);
            image.Save(locked, ImageFormat.Png);
            Thread.Sleep(130);
        }
        Until(() => received.Count > 0);
        Check(received.SequenceEqual([first]), "first save, lock retry or history filtering");

        emit!(2);
        Until(() => received.Count >= 2);
        string copy = received[1];
        Check(attempts == 3 && ScreenshotCollector.IsTemporary(copy) && !ScreenshotCollector.IsTemporary(first),
            "autosave + clipboard did not pair, or the clipboard retry was lost");
        using (var png = new Bitmap(copy))
            Check(png.GetPixel(1, 1).ToArgb() == Color.Orange.ToArgb(), "generated PNG cannot be read");
        collector.Release(first);
        collector.Release(copy);
        Check(!File.Exists(copy) && File.Exists(first), "release touched a saved file or leaked a snip");

        string renamed = Path.Combine(folder, "Screenshot 2.png");
        string partial = Path.ChangeExtension(renamed, ".part");
        image.Save(partial, ImageFormat.Png);
        File.Move(partial, renamed);
        Until(() => received.Count == 3);
        Check(received[2] == renamed, "a second, identical capture was lost");
        emit!(3);
        collector.Clear();
        initial!(4);
        emit!(5);
        Until(() => received.Count == 4);
        string final = received[3];
        collector.SetEnabled(false);
        Check(emit == null && File.Exists(final), "disable lost a held item or left a subscription");
        collector.Dispose();
        Check(!wrongThread, "delivery off the UI thread");
        Check(File.Exists(first) && File.Exists(renamed), "dispose touched originals");
        Check(!File.Exists(final), "dispose leaked a temporary copy");
    }

    sealed class Subscription(Action close) : IDisposable
    {
        public void Dispose() => close();
    }
}
