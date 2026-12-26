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

    // Url is the version that the store shows: OriginalUrl, or CutoutUrl when IsCutout is true.
    public sealed record ProductImageDto(
        long Id,
        string Url,
        int SortOrder,
        bool IsCutout,
        string OriginalUrl,
        string? CutoutUrl);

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

            var availabilityResult = await inventoryClient.ListAvailabilityAsync(
                [.. product.Variants.Select(variant => variant.Id)], cancellationToken);

            if (availabilityResult.IsFailure)
                return Result<Response>.Failure(availabilityResult.Error);

            var variants = product.Variants
                .Select(variant =>
                {
                    var availableQuantity = availabilityResult.Value.GetValueOrDefault(variant.Id);
                    return variant with { InStock = availableQuantity > 0, AvailableQuantity = availableQuantity };
                })
                .ToList();

            return Result<Response>.Success(new Response(product with { Variants = variants }));
        }
    }
}
