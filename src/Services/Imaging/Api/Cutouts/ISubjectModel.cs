using SkiaSharp;

namespace Vendora.Services.Imaging.Api.Cutouts;

public interface ISubjectModel
{
    // Width and height of the mask, whatever the shape of the image.
    const int MaskSize = 1024;

    // Returns MaskSize rows of MaskSize values: near 1 on the subject of the image and near 0 on its background.
    float[] FindSubject(SKBitmap image, CancellationToken cancellationToken);
}
