using SkiaSharp;
using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Imaging.Api.Cutouts;

public sealed class BackgroundRemover(ISubjectModel model)
{
    private const long MaxPixels = 50_000_000;

    // Longest side of the image that the cutout is taken from.
    private const int MaxSide = 1600;

    // An image with at least this share of fully transparent pixels has no background left to remove.
    private const double TransparentShare = 0.05;

    // Free space on each side, as a share of the product.
    private const float Margin = 0.02f;

    private const int WebpQuality = 85;

    internal static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    // Returns the product alone, as a square WebP. Null when the background of the image is transparent already.
    public Result<byte[]?> Remove(byte[] file, CancellationToken cancellationToken)
    {
        using var image = Read(file, out var origin);

        if (image is null)
            return Result<byte[]?>.Failure(Errors.Unreadable);

        if (IsBackgroundTransparent(image))
            return Result<byte[]?>.Success(null);

        using var upright = TurnUpright(image, origin);

        using var mask = SubjectMask.Create(model.FindSubject(upright, cancellationToken));

        if (mask is null)
            return Result<byte[]?>.Failure(Errors.NoSubject);

        return Result<byte[]?>.Success(CutOut(upright, mask));
    }

    // Returns null when the file is not an image, is damaged, or has too many pixels.
    private static SKBitmap? Read(byte[] file, out SKEncodedOrigin origin)
    {
        origin = SKEncodedOrigin.TopLeft;

        using var data = SKData.CreateCopy(file);
        using var codec = SKCodec.Create(data);

        // The size is in the first bytes of the file, so a huge image is refused before it takes any memory.
        if (codec is null || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
            return null;

        origin = codec.EncodedOrigin;

        // Phones save photos in a color space of their own (Display P3). The cutout is in sRGB, the one of the web.
        var bitmap = new SKBitmap(new SKImageInfo(
            codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb()));

        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) == SKCodecResult.Success)
        {
            bitmap.SetImmutable(); // Lets Skia draw from it without a copy.
            return bitmap;
        }

        bitmap.Dispose();
        return null;
    }

    private static bool IsBackgroundTransparent(SKBitmap image)
    {
        var pixels = image.GetPixelSpan();
        var transparent = 0;

        for (var i = 3; i < pixels.Length; i += 4)
            if (pixels[i] == 0)
                transparent++;

        return transparent >= TransparentShare * image.Width * image.Height;
    }

    // Applies the rotation that the camera only wrote down (EXIF), and shrinks large photos.
    private static SKBitmap TurnUpright(SKBitmap image, SKEncodedOrigin origin)
    {
        var onItsSide = origin >= SKEncodedOrigin.LeftTop;
        var width = onItsSide ? image.Height : image.Width;
        var height = onItsSide ? image.Width : image.Height;

        // The names say where the first row and the first column of the file belong.
        var turn = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, width, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, width, -1, 0, height, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, height, 0, 0, 1),
            _ => SKMatrix.Identity
        };

        var scale = Math.Min(1f, MaxSide / (float)Math.Max(width, height));
        var upright = new SKBitmap(image.Info.WithSize(
            Math.Max(1, (int)MathF.Round(width * scale)), Math.Max(1, (int)MathF.Round(height * scale))));

        using var canvas = new SKCanvas(upright);
        using var picture = SKImage.FromBitmap(image);

        canvas.Clear();
        canvas.Scale(scale);
        canvas.Concat(in turn);
        canvas.DrawImage(picture, 0, 0, Smooth);
        canvas.Flush();

        upright.SetImmutable();
        return upright;
    }

    private static byte[] CutOut(SKBitmap image, SubjectMask mask)
    {
        // The mask is always square, so it is stretched to the shape of the image.
        var scaleX = image.Width / (float)mask.Alpha.Width;
        var scaleY = image.Height / (float)mask.Alpha.Height;
        var product = new SKRect(
            mask.Bounds.Left * scaleX, mask.Bounds.Top * scaleY, mask.Bounds.Right * scaleX, mask.Bounds.Bottom * scaleY);

        var side = (int)MathF.Ceiling(Math.Max(product.Width, product.Height) * (1 + 2 * Margin));

        using var square = new SKBitmap(image.Info.WithSize(side, side));
        using var canvas = new SKCanvas(square);
        using var picture = SKImage.FromBitmap(image);
        using var maskPicture = SKImage.FromBitmap(mask.Alpha);
        using var keepMasked = new SKPaint { BlendMode = SKBlendMode.DstIn };

        canvas.Clear();
        canvas.Translate(side / 2f - product.MidX, side / 2f - product.MidY);
        canvas.DrawImage(picture, 0, 0, Smooth);
        canvas.DrawImage(maskPicture, new SKRect(0, 0, image.Width, image.Height), Smooth, keepMasked);
        canvas.Flush();

        using var webp = square.Encode(SKEncodedImageFormat.Webp, WebpQuality);
        return webp.ToArray();
    }

    public static class Errors
    {
        public static readonly Error Unreadable = Error.Validation(
            code: "product_image.unreadable",
            message: "The image cannot be read. It is damaged or has more than 50 megapixels.");

        public static readonly Error NoSubject = Error.Validation(
            code: "product_image.no_subject",
            message: "No product was found in the image.");
    }
}
