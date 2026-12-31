using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;

namespace Moss.Windows;

// Only the explicitly chosen image enters the draft. Keep the path, file name,
// embedded thumbnails and metadata out of both the upload and the mail body.
internal sealed class ContactScreenshot
{
    private const int MaxBytes = 1024 * 1024;
    internal string Mime { get; }
    internal byte[] Data { get; }

    private ContactScreenshot(string mime, byte[] data) => (Mime, Data) = (mime, data);

    internal static ContactScreenshot FromFile(string path)
    {
        try
        {
            Guid codec = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".png" => BitmapDecoder.PngDecoderId,
                ".jpg" or ".jpeg" => BitmapDecoder.JpegDecoderId,
                _ => throw new InvalidDataException("Choose a PNG or JPEG image.")
            };
            using var file = File.OpenRead(path);
            if (file.Length is <= 0 or > 16 * MaxBytes)
                throw new InvalidDataException("Choose a PNG or JPEG no larger than 16 MB.");
            Span<byte> header = stackalloc byte[8];
            file.ReadExactly(header);
            if (codec == BitmapDecoder.PngDecoderId
                ? header is not [137, 80, 78, 71, 13, 10, 26, 10]
                : header is not [255, 216, 255, ..])
                throw new InvalidDataException("Choose a valid PNG or JPEG image.");
            file.Position = 0;
            using var stream = file.AsRandomAccessStream();
            var decoder = BitmapDecoder.CreateAsync(codec, stream).AsTask().GetAwaiter().GetResult();
            uint width = decoder.PixelWidth, height = decoder.PixelHeight;
            if (decoder.FrameCount != 1 || width is 0 or > 8192 || height is 0 or > 8192 ||
                (ulong)width * height > 24_000_000)
                throw new InvalidDataException("Choose a single image up to 24 megapixels and 8,192 pixels per side.");

            // Scale before reading pixels. A smaller JPEG keeps very detailed
            // screenshots within the upload limit without cutting off edges.
            using var image = Decode(decoder, 1920);
            if (codec == BitmapDecoder.PngDecoderId && Encode(image, ImageFormat.Png) is { } png)
                return new("image/png", png);
            if (Encode(image, ImageFormat.Jpeg) is { } jpeg) return new("image/jpeg", jpeg);
            using var smaller = Decode(decoder, 1024);
            if (Encode(smaller, ImageFormat.Jpeg) is { } reduced) return new("image/jpeg", reduced);
            throw new InvalidDataException("Choose a smaller screenshot.");
        }
        catch (InvalidDataException) { throw; }
        catch (Exception error)
        {
            throw new InvalidDataException("Moss couldn’t read this image. Choose another PNG or JPEG.", error);
        }
    }

    private static Bitmap Decode(BitmapDecoder decoder, int longest)
    {
        double scale = Math.Min(1, (double)longest / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
        uint Scale(uint dimension) => (uint)Math.Max(1, Math.Round(scale * dimension));
        var transform = new BitmapTransform
        {
            ScaledWidth = Scale(decoder.PixelWidth),
            ScaledHeight = Scale(decoder.PixelHeight)
        };
        var data = decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage)
            .AsTask().GetAwaiter().GetResult();
        byte[] pixels = data.DetachPixelData();
        int w = (int)Scale(decoder.OrientedPixelWidth), h = (int)Scale(decoder.OrientedPixelHeight);
        if (pixels.Length != w * h * 4) throw new InvalidDataException("Choose a different screenshot.");
        var bitmap = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        try
        {
            var bits = bitmap.LockBits(new(0, 0, w, h), ImageLockMode.WriteOnly, bitmap.PixelFormat);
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

    private static byte[]? Encode(Bitmap image, ImageFormat format)
    {
        using var output = new MemoryStream();
        image.Save(output, format);
        return output.Length <= MaxBytes ? output.ToArray() : null;
    }
}
