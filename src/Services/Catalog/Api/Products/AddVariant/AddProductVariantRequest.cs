using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.AddVariant;

public sealed class AddProductVariantRequest
{
    public const string Pattern = "/{id:long}/variants";

    public string? Sku { get; init; }
    public string? Name { get; init; }
    public required decimal Price { get; init; }
    public required IReadOnlyList<long>? ImageIds { get; init; }

    public AddProductVariant.Command ToCommand(long productId)
    {
        return new AddProductVariant.Command(productId, Sku ?? "", Name ?? "", Price, ImageIds ?? []);
    }
}
