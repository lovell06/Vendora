using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.ArrangeImages;

public sealed class ArrangeProductImagesRequest
{
    public const string Pattern = "/{id:long}/images";

    public required IReadOnlyList<long>? OrderedImageIds { get; init; }
    public required long PrimaryImageId { get; init; }

    public ArrangeProductImages.Command ToCommand(long productId)
    {
        return new ArrangeProductImages.Command(productId, OrderedImageIds ?? [], PrimaryImageId);
    }
}
