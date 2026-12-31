using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CompareRevisions.Core;
using SkiaSharp;

namespace CompareRevisions;

/// <summary>One decoded snapshot. A missing image and an unreadable image have distinct messages.</summary>
internal sealed record ImageSnapshot(WriteableBitmap? Bitmap, string Info, string? Message,
    Matrix Orientation, int Width, int Height)
{
    // At four bytes per pixel, cap each uncompressed image at 128 MiB.
    private const long MaxPixels = 32L * 1024 * 1024;

    public static ImageSnapshot Decode(string? path)
    {
        static ImageSnapshot Empty(string info, string message) => new(null, info, message, Matrix.Identity, 0, 0);
        if (path == null) return Empty(T("NotPresent"), T("ImageMissing"));
        using var stream = File.OpenRead(path);
        var size = ComparisonRow.FormatSize(stream.Length);
        using var codec = SKCodec.Create(stream);
        if (codec == null) return Empty(size, T("ImageFailed"));
        var (w,h) = (codec.Info.Width, codec.Info.Height);
        // Respect the camera's EXIF orientation. The transform is applied around the image centre.
        var orientation = codec.EncodedOrigin switch
        {
            SKEncodedOrigin.TopRight => new Matrix(-1,0,0,1,0,0),
            SKEncodedOrigin.BottomRight => new Matrix(-1,0,0,-1,0,0),
            SKEncodedOrigin.BottomLeft => new Matrix(1,0,0,-1,0,0),
            SKEncodedOrigin.LeftTop => new Matrix(0,1,1,0,0,0),
            SKEncodedOrigin.RightTop => new Matrix(0,1,-1,0,0,0),
            SKEncodedOrigin.RightBottom => new Matrix(0,-1,-1,0,0,0),
            SKEncodedOrigin.LeftBottom => new Matrix(0,-1,1,0,0,0),
            _ => Matrix.Identity
        };
        var (width,height) = orientation.M11 == 0 ? (h,w) : (w,h);
        string format = codec.EncodedFormat == SKEncodedImageFormat.Webp ? "WebP" :
            codec.EncodedFormat.ToString().ToUpperInvariant();
        string info = $"{format}   ·   {width} × {height}   ·   {size}";
        if (w < 1 || h < 1 || w > 32768 || h > 32768 || (long)w * h > MaxPixels)
            return Empty(info, T("ImageLarge"));
        if (codec.FrameCount > 1) info += "   ·   " + T("FirstFrame");

        // Decode into Avalonia's buffer without duplicating a full-resolution image.
        var bitmap = new WriteableBitmap(new PixelSize(w,h), new Vector(96,96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        try
        {
            SKCodecResult result;
            using (var pixels = bitmap.Lock())
                result = codec.GetPixels(new SKImageInfo(w,h,SKColorType.Bgra8888,SKAlphaType.Premul),
                    pixels.Address, pixels.RowBytes, SKCodecOptions.Default);
            if (result == SKCodecResult.Success)
                return new(bitmap, info, null, orientation, width, height);
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
        bitmap.Dispose();
        return Empty(info, T("ImageFailed"));
    }
}

internal sealed record ImagePreview(ImageSnapshot A, ImageSnapshot B) : IDisposable
{
    public static bool Supports(string path) => Path.GetExtension(path).ToLowerInvariant() is
        ".png" or ".jpg" or ".jpeg" or ".jpe" or ".jfif" or ".gif" or ".webp" or ".bmp" or ".ico";

    public static ImagePreview Load(string? left, string? right, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var a = ImageSnapshot.Decode(left);
        try
        {
            token.ThrowIfCancellationRequested();
            return new(a, ImageSnapshot.Decode(right));
        }
        catch
        {
            a.Bitmap?.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        A.Bitmap?.Dispose();
        B.Bitmap?.Dispose();
    }
}
