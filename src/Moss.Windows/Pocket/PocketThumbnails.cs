using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;

namespace Moss.Windows;

// One cache per open panel. Only the UI thread reads, draws or releases a
// published bitmap. A scrolling list can leave at most one stale read in flight.
internal sealed class PocketThumbnails(Action invalidate) : IDisposable
{
    private sealed class Row(string path, int size)
    {
        internal readonly string Path = path;
        internal readonly int Size = size;
        internal Bitmap? Image;
        internal bool Folder, Ready;
    }

    private const int MaxRows = 16;
    // Closing and reopening the panel must not stack up large decoder buffers.
    private static readonly SemaphoreSlim Decoder = new(1, 1);
    private readonly List<Row> rows = [];
    private bool loading;
    private volatile bool disposed;

    internal void SetVisible(IReadOnlyList<string> paths, int first, int count)
    {
        first = Math.Clamp(first, 0, paths.Count);
        int end = first + Math.Clamp(count, 0, Math.Min(paths.Count - first, MaxRows));
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            int j = first;
            while (j < end && paths[j] != rows[i].Path) j++;
            if (j < end) continue;
            rows[i].Image?.Dispose();
            rows.RemoveAt(i);
        }
    }

    internal bool IsFolder(string path) =>
        Path.EndsInDirectorySeparator(path) || rows.Exists(row => row.Path == path && row.Folder);

    // Borrow for this paint only. Negative results stay cached too.
    internal Bitmap? Get(string path, int pixelSize)
    {
        if (disposed || pixelSize <= 0 || !Application.MessageLoop ||
            SynchronizationContext.Current is not WindowsFormsSynchronizationContext)
            return null;
        int size = Math.Min(pixelSize, 192);
        if (rows.Find(row => row.Path == path) is { } previous)
        {
            if (previous.Size == size) return previous.Image;
            previous.Image?.Dispose();
            rows.Remove(previous);
        }
        if (rows.Count == MaxRows) return null;
        rows.Add(new(path, size));
        if (!loading) _ = LoadRowsAsync();
        return null;
    }

    private async Task LoadRowsAsync()
    {
        loading = true;
        // Finish the paint first. It can replace the entire visible range.
        await Task.Yield();
        while (rows.Find(static row => !row.Ready) is { } row)
        {
            var (image, folder) = await Task.Run(() => ReadAsync(row.Path, row.Size));
            if (!rows.Contains(row))
            {
                image?.Dispose();
                continue;
            }
            row.Ready = true;
            row.Image = image;
            row.Folder = folder;
            if (image != null || folder) invalidate();
        }
        loading = false;
    }

    private async Task<(Bitmap? Image, bool Folder)> ReadAsync(string path, int size)
    {
        await Decoder.WaitAsync();
        try
        {
            if (disposed || path.Length > 4096 || FilePocket.PathKey(path) is not { Length: > 3 } key ||
                key.AsSpan().Count('\\') > 64 ||
                new DriveInfo(key[..3]).DriveType != DriveType.Fixed) return default;

            // Never descend through junctions or probe the contents of cloud
            // placeholders. Check parents first, before touching the leaf.
            const FileAttributes recallOnOpen = (FileAttributes)0x40000, recallOnData = (FileAttributes)0x400000;
            const FileAttributes skip = FileAttributes.Offline | FileAttributes.ReparsePoint | recallOnOpen | recallOnData;
            for (int i = key.IndexOf('\\', 3); i >= 0; i = key.IndexOf('\\', i + 1))
                if ((File.GetAttributes(key[..i]) & skip) != 0) return default;
            var attributes = File.GetAttributes(key);
            if ((attributes & FileAttributes.Directory) != 0) return (null, true);
            if ((attributes & skip) != 0) return default;

            // Bind to a known Windows decoder, never ask the shell for previews.
            Guid codec = Path.GetExtension(key).ToLowerInvariant() switch
            {
                ".png" => BitmapDecoder.PngDecoderId,
                ".jpg" or ".jpeg" or ".jfif" => BitmapDecoder.JpegDecoderId,
                ".gif" => BitmapDecoder.GifDecoderId,
                ".bmp" => BitmapDecoder.BmpDecoderId,
                ".webp" => BitmapDecoder.WebpDecoderId,
                _ => Guid.Empty
            };
            if (codec == Guid.Empty) return default;
            using var file = File.Open(key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (file.Length is <= 0 or > 16 * 1024 * 1024) return default;
            using var stream = file.AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(codec, stream);
            uint width = decoder.PixelWidth, height = decoder.PixelHeight;
            uint shorter = Math.Min(width, height);
            if (disposed || shorter == 0 || (ulong)width * height > 24_000_000 || Math.Max(width, height) > 16 * shorter)
                return default;

            // Scaling uses raw dimensions. Center-cropping happens after EXIF rotation.
            uint side = (uint)size;
            uint Scale(uint length) => (length * side + shorter / 2) / shorter;
            var transform = new BitmapTransform
            {
                ScaledWidth = Scale(width), ScaledHeight = Scale(height),
                Bounds = new BitmapBounds
                {
                    X = (Scale(decoder.OrientedPixelWidth) - side) / 2,
                    Y = (Scale(decoder.OrientedPixelHeight) - side) / 2,
                    Width = side, Height = side
                }
            };
            var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
            return disposed ? default : (CreateImage(data.DetachPixelData(), size), false);
        }
        catch (Exception)
        {
            // An unreadable, renamed, malformed or unsupported image keeps its file icon.
            return default;
        }
        finally { Decoder.Release(); }
    }

    private static Bitmap? CreateImage(byte[] pixels, int size)
    {
        if (pixels.Length != size * size * 4) return null;
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        try
        {
            var bits = bitmap.LockBits(new(0, 0, size, size), ImageLockMode.WriteOnly, bitmap.PixelFormat);
            try { Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length); }
            finally { bitmap.UnlockBits(bits); }
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        disposed = true;
        foreach (var row in rows) row.Image?.Dispose();
        rows.Clear();
    }
}
