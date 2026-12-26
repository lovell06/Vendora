using SkiaSharp;
using Vendora.Services.Imaging.Api.Cutouts;

namespace Vendora.UnitTests.Imaging;

// Answers with a mask made by the test. The image is disposed afterwards, so onImage has to read what it needs.
internal sealed class FakeSubjectModel(float[] mask, Action<SKBitmap>? onImage = null) : ISubjectModel
{
    private int _calls;

    public int Calls => _calls;

    public float[] FindSubject(SKBitmap image, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        onImage?.Invoke(image);
        return mask;
    }

    // Certainty 1 inside the rectangles, 0 elsewhere.
    public static float[] Mask(params SKRectI[] subjects)
    {
        const int size = ISubjectModel.MaskSize;
        var mask = new float[size * size];

        foreach (var subject in subjects)
            for (var y = subject.Top; y < subject.Bottom; y++)
                Array.Fill(mask, 1f, y * size + subject.Left, subject.Width);

        return mask;
    }
}
