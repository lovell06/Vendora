using Vendora.Services.Catalog.Application.Abstractions.Clients.Inventory;

namespace Vendora.Services.Catalog.Application.Products;

// What an admin sees, including hidden and deleted products. GetProduct is the storefront version.
public static class GetManagedProduct
{
    public sealed record Query(long Id) : IQuery<Response>;

    public sealed record Response(ProductDto Product);

    public sealed record ProductDto(
        long Id,
        string Name,
        string? Description,
        string Brand,
        CategoryDto Category,
        string Currency,
        string Status,
        bool IsVisible,
        DateTimeOffset CreatedAt,
        DateTimeOffset? UpdatedAt,
        DateTimeOffset? DeletedAt,
        IReadOnlyList<ProductVariantDto> Variants,
        IReadOnlyList<ProductImageDto> Images);

    public sealed record ProductVariantDto(
        long Id,
        string Sku,
        string Name,
        decimal Price,
        DateTimeOffset? DeletedAt,
        IReadOnlyList<long> ImageIds,
        bool InStock = false,
        int AvailableQuantity = 0);

    public sealed record ProductImageDto(long Id, string Url, int SortOrder);

    public sealed record CategoryDto(int Id, string Name);

    public static class Errors
    {
        public static readonly Error ProductNotFound = Error.NotFound(
            code: "product_management.not_found",
            message: "Product is not found.");
    }

    public interface IQueryService
    {
        Task<ProductDto?> ExecuteAsync(Query query, CancellationToken cancellationToken);
    }

    public sealed class Handler(
        IQueryService queryService,
        IInventoryClient inventoryClient) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            var product = await queryService.ExecuteAsync(query, cancellationToken);

            if (product is null)
                return Result<Response>.Failure(Errors.ProductNotFound);

            var variants = new List<ProductVariantDto>(product.Variants.Count);

            foreach (var variant in product.Variants)
            {
                var availabilityResult = await inventoryClient.CheckAvailabilityAsync(variant.Id, cancellationToken);

                if (availabilityResult.IsSuccess)
                {
                    variants.Add(variant with
                    {
                        InStock = availabilityResult.Value.IsAvailable,
                        AvailableQuantity = availabilityResult.Value.AvailableQuantity
                    });
                }
                // Variant has no inventory record yet: treat as out of stock.
                else if (availabilityResult.Error.Type == ErrorType.NotFound)
                {
                    variants.Add(variant);
                }
                else
                {
                    return Result<Response>.Failure(availabilityResult.Error);
                }
            }

            return Result<Response>.Success(new Response(product with { Variants = variants }));
        }
    }
}
