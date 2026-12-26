using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.AddImages;

public sealed class AddProductImagesRequest
{
    public const string Pattern = "/{id:long}/images";

    public IReadOnlyList<IFormFile> Images { get; init; } = [];
    public IReadOnlyList<IFormFile>? Cutouts { get; init; }
    public IReadOnlyList<int>? CutoutImageIndexes { get; init; }
    public IReadOnlyList<int>? DisplayCutoutIndexes { get; init; }

    public AddProductImages.Command ToCommand(long productId)
    {
        return new AddProductImages.Command(
            productId,
            [.. Images.Select(file => new ProductImageUpload(file.OpenReadStream, file.ContentType, file.Length))],
            CutoutUploads.Create(Cutouts, CutoutImageIndexes, DisplayCutoutIndexes));
    }
}
