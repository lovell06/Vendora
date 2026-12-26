using Microsoft.ML.OnnxRuntime;
using SkiaSharp;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace Vendora.Services.Imaging.Api.Cutouts;

// IS-Net trained for general use (https://github.com/xuebinqin/DIS), as published by rembg in ONNX format.
public sealed class IsNetSubjectModel : ISubjectModel, IDisposable
{
    private const int Size = ISubjectModel.MaskSize;

    private readonly InferenceSession _session;

    public IsNetSubjectModel(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"The model is not at '{path}'. The README of Imaging tells where to get it.", path);

        // The arena would keep the memory of an image for the next one, which may come hours later.
        using var options = new SessionOptions { IntraOpNumThreads = 2, EnableCpuMemArena = false };
        _session = new InferenceSession(path, options);
    }

    public float[] FindSubject(SKBitmap image, CancellationToken cancellationToken)
    {
        using var input = OrtValue.CreateTensorValueFromMemory(ToTensor(image), [1, 3, Size, Size]);

        // Stops a run whose caller has gone, so that the next image does not wait for it.
        using var run = new RunOptions();
        using var stop = cancellationToken.Register(() => run.Terminate = true);

        try
        {
            // The first output is the finished mask. The others are earlier stages of it.
            using var outputs = _session.Run(run, [_session.InputNames[0]], [input], [_session.OutputNames[0]]);
            return outputs[0].GetTensorDataAsSpan<float>().ToArray();
        }
        catch (OnnxRuntimeException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
    }

    // All reds, then all greens, then all blues, each from -0.5 to 0.5.
    private static float[] ToTensor(SKBitmap image)
    {
        using var small = new SKBitmap(new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using (var canvas = new SKCanvas(small))
        using (var picture = SKImage.FromBitmap(image))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawImage(picture, new SKRect(0, 0, Size, Size), BackgroundRemover.Smooth);
        }

        var pixels = small.GetPixelSpan();
        var tensor = new float[3 * Size * Size];

        for (var i = 0; i < Size * Size; i++)
            for (var channel = 0; channel < 3; channel++)
                tensor[channel * Size * Size + i] = pixels[i * 4 + channel] / 255f - 0.5f;

        return tensor;
    }

    public void Dispose() => _session.Dispose();
}
