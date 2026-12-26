using Vendora.Services.Catalog.Application.Abstractions.Clients.Inventory;

namespace Vendora.Services.Catalog.Application.Products;

public static class GetProduct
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
        IReadOnlyList<ProductVariantDto> Variants,
        IReadOnlyList<ProductImageDto> Images);

    public sealed record ProductImageDto(long Id, string Url, int SortOrder, bool IsCutout);

    public sealed record ProductVariantDto(
        long Id,
        string Sku,
        string Name,
        decimal Price,
        IReadOnlyList<long> ImageIds,
        bool InStock = false,
        int AvailableQuantity = 0);

    public sealed record CategoryDto(int Id, string Name);

    public interface IQueryService
    {
        Task<ProductDto?> ExecuteAsync(Query query, CancellationToken cancellationToken);
    }

    public sealed class Handler(
        IQueryService getProductQueryService,
        IInventoryClient inventoryClient) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            var product = await getProductQueryService.ExecuteAsync(query, cancellationToken);

            if (product is null)
            {
                return Result<Response>.Failure(new Error
                {
                    Code = "product_retrieval.not_found",
                    Message = "Product is not exists.",
                    Type = ErrorType.NotFound
                });
            }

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
