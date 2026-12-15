using SkiaSharp;

namespace Chalker.Web.Operations;

/// <summary>
/// Reduces a photo before it is sent to the model (#491): a bigger photo costs time and reads no better. The browser
/// already does it; this is the same reduction for a photo that arrives larger (no script, command line). .NET has no
/// image codec outside Windows, hence SkiaSharp (MIT; its native part for Linux has no system dependency, which suits
/// the chiseled image).
/// </summary>
internal static class PhotoResizer
{
    /// <summary>
    /// The photo as a JPEG whose longest side is at most <paramref name="maxSide"/> pixels, turned upright. A photo that
    /// is small enough, or that cannot be decoded, is returned as it is: the reader then fails the way it always did.
    /// </summary>
    public static (byte[] Photo, string ContentType) Reduce(byte[] photo, string contentType, int maxSide)
    {
        using var data = SKData.CreateCopy(photo);
        using var codec = SKCodec.Create(data);
        if (codec is null || Math.Max(codec.Info.Width, codec.Info.Height) <= maxSide)
        {
            return (photo, contentType);
        }

        var origin = codec.EncodedOrigin;
        using var decoded = SKBitmap.Decode(codec);
        if (decoded is null)
        {
            return (photo, contentType);
        }

        // Upright, so that the reduced JPEG, which carries no EXIF, shows the board the way it was held.
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (width, height) = swap ? (decoded.Height, decoded.Width) : (decoded.Width, decoded.Height);
        var scale = Math.Min(1f, (float)maxSide / Math.Max(width, height));
        var (outWidth, outHeight) = ((int)Math.Max(1, Math.Round(width * scale)), (int)Math.Max(1, Math.Round(height * scale)));
        using var surface = SKSurface.Create(new SKImageInfo(outWidth, outHeight, SKColorType.Rgba8888, SKAlphaType.Opaque));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        canvas.Scale(scale);
        canvas.Concat(Upright(origin, decoded.Width, decoded.Height));
        using var image = SKImage.FromBitmap(decoded);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKCubicResampler.Mitchell));
        using var snapshot = surface.Snapshot();
        using var jpeg = snapshot.Encode(SKEncodedImageFormat.Jpeg, 85);
        return (jpeg.ToArray(), "image/jpeg");
    }

    /// <summary>The matrix that turns an image stored with the EXIF origin <paramref name="origin"/> upright (w and h are the stored size).</summary>
    private static SKMatrix Upright(SKEncodedOrigin origin, int w, int h) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}
