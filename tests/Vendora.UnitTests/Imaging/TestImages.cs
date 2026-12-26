using SkiaSharp;

namespace Vendora.UnitTests.Imaging;

internal static class TestImages
{
    public static byte[] Plain(
        int width, int height, SKColor color, SKEncodedImageFormat format = SKEncodedImageFormat.Png,
        SKColorSpace? colorSpace = null, SKRectI transparent = default)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(
            width, height, SKColorType.Rgba8888, SKAlphaType.Premul, colorSpace));

        // Row by row, because a canvas would convert the color to the color space.
        var row = Enumerable.Repeat(new[] { color.Red, color.Green, color.Blue, (byte)255 }, width).SelectMany(p => p).ToArray();
        for (var y = 0; y < height; y++)
            row.CopyTo(bitmap.GetPixelSpan()[(y * bitmap.RowBytes)..]);

        for (var y = transparent.Top; y < transparent.Bottom; y++)
            bitmap.GetPixelSpan().Slice(y * bitmap.RowBytes + transparent.Left * 4, transparent.Width * 4).Clear();

        return Encode(bitmap, format);
    }

    // A photo of 80 x 40 with a red, green, blue and black quarter (clockwise from the top left), stored the way
    // a camera with this EXIF orientation stores it.
    public static byte[] PhotoWithOrientation(int orientation)
    {
        const int width = 80, height = 40;
        var onItsSide = orientation >= 5;

        using var stored = new SKBitmap(onItsSide ? height : width, onItsSide ? width : height);

        for (var row = 0; row < stored.Height; row++)
        for (var column = 0; column < stored.Width; column++)
        {
            // Where the stored pixel belongs in the photo, by the EXIF specification.
            var (x, y) = orientation switch
            {
                1 => (column, row),
                2 => (width - 1 - column, row),
                3 => (width - 1 - column, height - 1 - row),
                4 => (column, height - 1 - row),
                5 => (row, column),
                6 => (width - 1 - row, column),
                7 => (width - 1 - row, height - 1 - column),
                8 => (row, height - 1 - column),
                _ => throw new ArgumentOutOfRangeException(nameof(orientation))
            };

            stored.SetPixel(column, row, (x < width / 2, y < height / 2) switch
            {
                (true, true) => SKColors.Red,
                (false, true) => SKColors.Lime,
                (false, false) => SKColors.Blue,
                (true, false) => SKColors.Black
            });
        }

        var jpeg = Encode(stored, SKEncodedImageFormat.Jpeg);

        // An EXIF block with nothing but the orientation, right after the two bytes that start every JPEG.
        byte[] exif =
        [
            0xFF, 0xE1, 0, 34, .. "Exif\0\0"u8, .. "MM"u8, 0, 42, 0, 0, 0, 8,
            0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0, 0, 0, 0, 0
        ];

        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using var data = bitmap.Encode(format, 100);
        return data.ToArray();
    }
}
