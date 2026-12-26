using SkiaSharp;

namespace Vendora.Services.Imaging.Api.Cutouts;

// The answer of the model as an alpha channel, without the specks that it sometimes leaves far from the subject.
public sealed class SubjectMask : IDisposable
{
    private const int Size = ISubjectModel.MaskSize;

    // The model gives about 0.01 at most for an empty table and 1.00 for a product.
    private const float MinCertainty = 0.5f;

    // Fainter pixels, such as shadows, do not count as the edge of the subject.
    private const byte MinVisibleAlpha = 40;

    // A separate part smaller than this share of the largest one is a speck.
    private const double SpeckShare = 0.01;

    private SubjectMask(SKBitmap alpha, SKRectI bounds)
    {
        Alpha = alpha;
        Bounds = bounds;
    }

    public SKBitmap Alpha { get; }

    public SKRectI Bounds { get; }

    // Returns null when the model did not find a subject.
    public static SubjectMask? Create(float[] values)
    {
        var min = values.Min();
        var max = values.Max();

        if (max < MinCertainty || min == max)
            return null;

        // Stretched to the full range, so that the background is fully transparent and the subject fully opaque.
        var alpha = Array.ConvertAll(values, value => (byte)MathF.Round(255 * (value - min) / (max - min)));

        var bounds = RemoveSpecks(alpha);

        var bitmap = new SKBitmap(new SKImageInfo(Size, Size, SKColorType.Alpha8, SKAlphaType.Premul));
        alpha.CopyTo(bitmap.GetPixelSpan());
        bitmap.SetImmutable();

        return new SubjectMask(bitmap, bounds);
    }

    // Returns the bounds of what is left.
    private static SKRectI RemoveSpecks(byte[] alpha)
    {
        var parts = FindParts(alpha);
        var minSize = parts.Max(part => part.Pixels.Count) * SpeckShare;
        var bounds = SKRectI.Empty;

        foreach (var part in parts)
        {
            if (part.Pixels.Count >= minSize)
                bounds = bounds.IsEmpty ? part.Bounds : SKRectI.Union(bounds, part.Bounds);
            else
                part.Pixels.ForEach(pixel => alpha[pixel] = 0);
        }

        return bounds;
    }

    // A part is a group of visible pixels that touch each other.
    private static List<(List<int> Pixels, SKRectI Bounds)> FindParts(byte[] alpha)
    {
        var parts = new List<(List<int>, SKRectI)>();
        var seen = new bool[alpha.Length];

        for (var start = 0; start < alpha.Length; start++)
        {
            if (seen[start] || alpha[start] < MinVisibleAlpha)
                continue;

            var pixels = new List<int> { start };
            seen[start] = true;

            int left = Size, top = Size, right = 0, bottom = 0;

            // The list grows while it is read: each pixel adds its visible neighbours.
            for (var i = 0; i < pixels.Count; i++)
            {
                var (y, x) = Math.DivRem(pixels[i], Size);

                left = Math.Min(left, x);
                right = Math.Max(right, x + 1);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y + 1);

                if (x > 0) Visit(pixels[i] - 1);
                if (x < Size - 1) Visit(pixels[i] + 1);
                if (y > 0) Visit(pixels[i] - Size);
                if (y < Size - 1) Visit(pixels[i] + Size);
            }

            parts.Add((pixels, new SKRectI(left, top, right, bottom)));

            void Visit(int pixel)
            {
                if (seen[pixel] || alpha[pixel] < MinVisibleAlpha)
                    return;

                seen[pixel] = true;
                pixels.Add(pixel);
            }
        }

        return parts;
    }

    public void Dispose() => Alpha.Dispose();
}
