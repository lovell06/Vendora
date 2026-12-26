using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products;

// The optional form fields for cutouts, which creating a product and adding images have in common:
// Cutouts (files), CutoutImageIndexes (the image that each file belongs to) and
// DisplayCutoutIndexes (the images that the store shows without their background).
// A field that the form leaves out is null.
public static class CutoutUploads
{
    public static ProductCutoutUploads Create(
        IReadOnlyList<IFormFile>? files,
        IReadOnlyList<int>? imageIndexes,
        IReadOnlyList<int>? displayIndexes)
    {
        return new ProductCutoutUploads(
            [.. (files ?? []).Select(file => new ProductImageUpload(file.OpenReadStream, file.ContentType, file.Length))],
            imageIndexes ?? [],
            displayIndexes ?? []);
    }
}
