using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.RemoveVariant;

public sealed class RemoveProductVariantRequest
{
    public const string Pattern = "/{id:long}/variants/{variantId:long}";

    public long Id { get; init; }
    public long VariantId { get; init; }

    public RemoveProductVariant.Command ToCommand()
    {
        return new RemoveProductVariant.Command(Id, VariantId);
    }
}
