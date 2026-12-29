using System.Drawing.Imaging;
using Moss.Windows;

internal static class PocketThumbnailChecks
{
    internal static void Run()
    {
        var directory = Directory.CreateTempSubdirectory("Moss-previews-");
        using var pump = new ApplicationContext();
        Exception? failure = null;
        Application.Idle += Start;
        try { Application.Run(pump); }
        finally { directory.Delete(recursive: true); }
        if (failure != null) throw new Exception("Pocket thumbnail checks failed", failure);

        async void Start(object? sender, EventArgs args)
        {
            Application.Idle -= Start;
            try { await CheckPreviews(directory.FullName); }
            catch (Exception error) { failure = error; }
            finally { pump.ExitThread(); }
        }
    }

    private static async Task CheckPreviews(string root)
    {
        string png = Path.Combine(root, "雪 🌱.PNG"), jpeg = Path.Combine(root, "photo.jpg");
        using (var source = new Bitmap(120, 40))
        {
            using var g = Graphics.FromImage(source);
            g.Clear(Color.Transparent);
            using var brush = new SolidBrush(Color.FromArgb(128, 10, 210, 60));
            g.FillRectangle(brush, 40, 0, 40, 40);
            source.Save(png, ImageFormat.Png);
            g.Clear(Color.Red);
            g.FillRectangle(Brushes.Blue, 60, 0, 60, 40);
            SaveRotated(source, jpeg);
        }
        string broken = Path.Combine(root, "broken.png"), text = Path.Combine(root, "notes.txt");
        string large = Path.Combine(root, "large.png"), missing = Path.Combine(root, "gone.gif");
        string offline = Path.Combine(root, "offline.png"), wide = Path.Combine(root, "panorama.png");
        File.WriteAllText(broken, "No image here");
        File.Copy(png, text);
        File.Copy(png, large);
        using (var file = File.OpenWrite(large)) file.SetLength(17 * 1024 * 1024);
        File.Copy(png, offline);
        File.SetAttributes(offline, FileAttributes.Offline);
        using (var strip = new Bitmap(2048, 2)) strip.Save(wide, ImageFormat.Png);

        int thread = Environment.CurrentManagedThreadId, repaints = 0;
        bool wrongThread = false;
        using var cache = new PocketThumbnails(() =>
        {
            wrongThread |= thread != Environment.CurrentManagedThreadId;
            repaints++;
        });
        string[] fallback = [broken, text, large, missing, wide, offline, root];
        string[] paths = [.. fallback, png, jpeg];
        cache.SetVisible(paths, 0, paths.Length);
        foreach (string path in paths)
            Check(cache.Get(path, 32) == null, "returned a new preview synchronously");
        await WaitFor(() => cache.Get(jpeg, 32) != null);
        Check(!wrongThread && repaints == 3, "invalidated on the wrong thread or reloaded a failed file");
        Check(cache.IsFolder(root) && !cache.IsFolder(png), "misidentified a folder");
        foreach (string path in fallback)
            Check(cache.Get(path, 32) == null, "showed an unsupported file");
        var green = cache.Get(png, 32)!;
        Check(green.Size == new Size(32, 32) && green.GetPixel(2, 20) is { A: 128, G: > 200, B: < 80 },
            "lost transparency or squashed a wide PNG");
        var rotated = cache.Get(jpeg, 32)!;
        Check(rotated.GetPixel(16, 3).R > 200 && rotated.GetPixel(16, 28).B > 200,
            "ignored JPEG orientation when cropping");
        using (File.Open(png, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        cache.SetVisible(paths, paths.Length - 1, 1);
        Check(ReferenceEquals(cache.Get(jpeg, 32), rotated) && !cache.IsFolder(root), "kept hidden rows or lost visible rows");
        cache.SetVisible(paths, paths.Length - 2, 2);
        Check(cache.Get(png, 32) == null, "kept a hidden preview");
        cache.SetVisible(paths, paths.Length - 1, 1);
        Check(cache.Get(jpeg, 64) == null, "kept the old DPI");
        await WaitFor(() => cache.Get(jpeg, 64)?.Width == 64);
        Check(!wrongThread && repaints == 4, "published a stale preview after scrolling or left the UI thread");
        cache.Dispose();
        Check(cache.Get(jpeg, 64) == null, "served an image after closing the panel");
    }

    // A synthetic JPEG with a single little-endian EXIF orientation tag, 6 = 90° clockwise.
    private static void SaveRotated(Bitmap source, string path)
    {
        using var encoded = new MemoryStream();
        source.Save(encoded, ImageFormat.Jpeg);
        using var file = File.Create(path);
        file.Write([0xff, 0xd8, 0xff, 0xe1, 0, 34, 69, 120, 105, 102, 0, 0,
            73, 73, 42, 0, 8, 0, 0, 0, 1, 0, 0x12, 1, 3, 0, 1, 0, 0, 0, 6, 0, 0, 0, 0, 0, 0, 0]);
        encoded.Position = 2;
        encoded.CopyTo(file);
    }

    private static async Task WaitFor(Func<bool> ready)
    {
        long deadline = Environment.TickCount64 + 10_000;
        while (!ready() && Environment.TickCount64 < deadline) await Task.Delay(5);
        Check(ready(), "timed out decoding synthetic images");
    }

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException($"Pocket thumbnails {reason}");
    }
}
