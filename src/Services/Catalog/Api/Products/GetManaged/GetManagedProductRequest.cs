using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.GetManaged;

public sealed class GetManagedProductRequest
{
    public const string Pattern = "/manage/{id:long}";

    public long Id { get; init; }

    public GetManagedProduct.Query ToQuery()
    {
        return new GetManagedProduct.Query(Id);
    }
}
