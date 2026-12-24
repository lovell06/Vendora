using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.ListManaged;

public sealed class ListManagedProductsRequest
{
    public const string Pattern = "/manage";

    public int Page { get; init; }
    public int Size { get; init; }
    public string? Search { get; init; }
    public int? CategoryId { get; init; }
    public string? State { get; init; }

    public ListManagedProducts.Query ToQuery()
    {
        return new ListManagedProducts.Query(Page, Size, Search, CategoryId, State);
    }
}
