using SkiaSharp;
using Vendora.Services.Imaging.Api.Cutouts;

namespace Vendora.UnitTests.Imaging;

// Uses the real model, a file of 179 MB that is not in the repository. Runs only when asked for:
// dotnet run --project tests/Vendora.UnitTests -- -explicit only
public sealed class IsNetSubjectModelTests
{
    [Fact(Explicit = true)]
    public void Finds_a_product_on_a_table_and_nothing_on_an_empty_one()
    {
        using var model = new IsNetSubjectModel(FindModel());

        using var table = new SKBitmap(1200, 900);
        using var canvas = new SKCanvas(table);
        using var paint = new SKPaint { IsAntialias = true };

        paint.Shader = SKShader.CreateLinearGradient(
            new SKPoint(0, 0), new SKPoint(0, 900), [new SKColor(214, 196, 170), new SKColor(176, 150, 118)], SKShaderTileMode.Clamp);
        canvas.DrawRect(0, 0, 1200, 900, paint);

        Assert.InRange(model.FindSubject(table, CancellationToken.None).Max(), 0f, 0.5f);

        // A blue mug in the middle.
        paint.Shader = null;
        paint.Color = new SKColor(24, 74, 160);
        canvas.DrawRoundRect(450, 300, 250, 300, 30, 30, paint);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 32;
        canvas.DrawOval(715, 440, 70, 85, paint);

        using var mask = SubjectMask.Create(model.FindSubject(table, CancellationToken.None));

        Assert.NotNull(mask);
        Assert.InRange(mask.Bounds.Left, 370, 400);   // 450 of 1200
        Assert.InRange(mask.Bounds.Right, 670, 700);  // 801 of 1200
        Assert.InRange(mask.Bounds.Top, 325, 355);    // 300 of 900
        Assert.InRange(mask.Bounds.Bottom, 670, 700); // 600 of 900
    }

    private static string FindModel()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Vendora.slnx")))
            folder = folder.Parent;

        Assert.NotNull(folder);
        return Path.Combine(folder.FullName, "src/Services/Imaging/Api/models/isnet-general-use.onnx");
    }
}
