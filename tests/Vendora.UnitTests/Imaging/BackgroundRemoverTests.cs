using SkiaSharp;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Imaging.Api.Cutouts;

namespace Vendora.UnitTests.Imaging;

public sealed class BackgroundRemoverTests
{
    // The middle quarter of the image.
    private static readonly SKRectI Middle = new(256, 256, 768, 768);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Photo_is_turned_upright(int orientation)
    {
        var checkedPhoto = false;

        Remove(TestImages.PhotoWithOrientation(orientation), FakeSubjectModel.Mask(Middle), photo =>
        {
            Assert.Equal((80, 40), (photo.Width, photo.Height));
            AssertColor(SKColors.Red, photo.GetPixel(20, 10));
            AssertColor(SKColors.Lime, photo.GetPixel(60, 10));
            AssertColor(SKColors.Blue, photo.GetPixel(60, 30));
            AssertColor(SKColors.Black, photo.GetPixel(20, 30));
            checkedPhoto = true;
        });

        Assert.True(checkedPhoto);
    }

    [Fact]
    public void Colors_of_a_wide_gamut_photo_stay_the_same()
    {
        // The red of sRGB, written in the color space of recent phones.
        using var displayP3 = SKColorSpace.CreateRgb(SKColorSpaceTransferFn.Srgb, SKColorSpaceXyz.DisplayP3);
        var photo = TestImages.Plain(100, 100, new SKColor(234, 51, 35), colorSpace: displayP3);

        using var cutout = Decode(Remove(photo, FakeSubjectModel.Mask(Middle)));

        AssertColor(SKColors.Red, cutout.GetPixel(cutout.Width / 2, cutout.Height / 2));
    }

    [Fact]
    public void Large_photo_is_shrunk()
    {
        Remove(TestImages.Plain(3200, 1000, SKColors.Red), FakeSubjectModel.Mask(Middle), photo =>
            Assert.Equal((1600, 500), (photo.Width, photo.Height)));
    }

    [Fact]
    public void Cutout_is_a_square_with_the_product_in_the_middle()
    {
        // The product is 500 x 125 in the image, near the top left.
        var product = new SKRectI(0, 0, 512, 256);

        using var cutout = Decode(Remove(TestImages.Plain(1000, 500, SKColors.Red), FakeSubjectModel.Mask(product)));

        Assert.Equal((520, 520), (cutout.Width, cutout.Height)); // 2% more on each side.
        AssertColor(SKColors.Red, cutout.GetPixel(260, 260));

        Assert.Equal(255, cutout.GetPixel(15, 260).Alpha);
        Assert.Equal(0, cutout.GetPixel(5, 260).Alpha);
        Assert.Equal(0, cutout.GetPixel(515, 260).Alpha);
        Assert.Equal(255, cutout.GetPixel(260, 203).Alpha);
        Assert.Equal(0, cutout.GetPixel(260, 192).Alpha);
        Assert.Equal(0, cutout.GetPixel(260, 328).Alpha);
    }

    [Fact]
    public void Specks_far_from_the_product_are_dropped()
    {
        var photo = TestImages.Plain(1024, 1024, SKColors.Red);
        var speck = new SKRectI(10, 10, 20, 20);

        using var cutout = Decode(Remove(photo, FakeSubjectModel.Mask(Middle, speck)));

        Assert.Equal(533, cutout.Width); // The product is 512 wide.
    }

    [Fact]
    public void Parts_of_one_product_stay_together()
    {
        var photo = TestImages.Plain(1024, 1024, SKColors.Red);

        // Two shoes: 512 wide in all.
        using var cutout = Decode(Remove(
            photo, FakeSubjectModel.Mask(new SKRectI(256, 400, 456, 600), new SKRectI(568, 400, 768, 600))));

        Assert.Equal(533, cutout.Width);
    }

    [Fact]
    public void Image_with_a_transparent_background_needs_no_cutout()
    {
        var model = new FakeSubjectModel(FakeSubjectModel.Mask(Middle));

        // 5% of the image.
        var result = new BackgroundRemover(model).Remove(
            TestImages.Plain(100, 100, SKColors.Red, transparent: new SKRectI(0, 0, 100, 5)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal(0, model.Calls);
    }

    [Fact]
    public void Small_transparent_spot_stays_transparent()
    {
        var photo = TestImages.Plain(1000, 1000, SKColors.Red, transparent: new SKRectI(450, 450, 550, 550));

        using var cutout = Decode(Remove(photo, FakeSubjectModel.Mask(Middle)));

        Assert.Equal(0, cutout.GetPixel(cutout.Width / 2, cutout.Height / 2).Alpha);
        Assert.Equal(255, cutout.GetPixel(cutout.Width / 4, cutout.Height / 2).Alpha);
    }

    public static TheoryData<string, byte[]> UnreadableFiles
    {
        get
        {
            var photo = TestImages.Plain(200, 200, SKColors.Red, SKEncodedImageFormat.Jpeg);

            return new TheoryData<string, byte[]>
            {
                { "empty", [] },
                { "text", "not an image"u8.ToArray() },
                { "cut off", photo[..^200] }
            };
        }
    }

    [Theory]
    [MemberData(nameof(UnreadableFiles), DisableDiscoveryEnumeration = true)]
    public void Damaged_file_is_refused(string _, byte[] file)
    {
        AssertError("product_image.unreadable", file, FakeSubjectModel.Mask(Middle));
    }

    [Fact]
    public void Image_with_too_many_pixels_is_refused()
    {
        // 50.01 megapixels, but only a small file.
        using var huge = new SKBitmap(10_000, 5_001, SKColorType.Gray8, SKAlphaType.Opaque);
        using var file = huge.Encode(SKEncodedImageFormat.Png, 100);

        AssertError("product_image.unreadable", file.ToArray(), FakeSubjectModel.Mask(Middle));
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0f, 0.49f)]
    [InlineData(1f, 1f)]
    public void Image_without_a_product_is_refused(float background, float subject)
    {
        var mask = FakeSubjectModel.Mask(Middle).Select(value => value == 1f ? subject : background).ToArray();

        AssertError("product_image.no_subject", TestImages.Plain(100, 100, SKColors.Red), mask);
    }

    private static byte[] Remove(byte[] file, float[] mask, Action<SKBitmap>? onImage = null)
    {
        var result = new BackgroundRemover(new FakeSubjectModel(mask, onImage)).Remove(file, CancellationToken.None);

        Assert.True(result.IsSuccess);
        return Assert.IsType<byte[]>(result.Value);
    }

    private static void AssertError(string code, byte[] file, float[] mask)
    {
        var result = new BackgroundRemover(new FakeSubjectModel(mask)).Remove(file, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(code, result.Error.Code);
    }

    private static SKBitmap Decode(byte[] cutout)
    {
        using var codec = SKCodec.Create(new MemoryStream(cutout));
        Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);

        return SKBitmap.Decode(cutout);
    }

    // JPEG and WebP change colors a little.
    private static void AssertColor(SKColor expected, SKColor actual)
    {
        Assert.InRange(actual.Red, expected.Red - 6, expected.Red + 6);
        Assert.InRange(actual.Green, expected.Green - 6, expected.Green + 6);
        Assert.InRange(actual.Blue, expected.Blue - 6, expected.Blue + 6);
    }
}
