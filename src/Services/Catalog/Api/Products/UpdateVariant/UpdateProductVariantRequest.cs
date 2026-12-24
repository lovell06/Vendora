using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.UpdateVariant;

public sealed class UpdateProductVariantRequest
{
    public const string Pattern = "/{id:long}/variants/{variantId:long}";

    public string? Name { get; init; }
    public required decimal Price { get; init; }
    public required IReadOnlyList<long>? ImageIds { get; init; }

    public UpdateProductVariant.Command ToCommand(long productId, long variantId)
    {
        return new UpdateProductVariant.Command(productId, variantId, Name ?? "", Price, ImageIds ?? []);
    }
}
