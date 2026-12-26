using Vendora.Services.Catalog.Application.Abstractions.Clients.Inventory;

namespace Vendora.Services.Catalog.Application.Products;

public static class ListProducts
{
    public const int MaxSize = 100;

    public sealed record Query(int? CategoryId, int Page, int Size, string? Search = null) : IQuery<Response>;

    public sealed record Response(
        CategoryDto? Category,
        int Page,
        int TotalCount,
        IReadOnlyList<ProductDto> Products);

    public sealed record CategoryDto(int Id, string Name);

    // InStock tells whether at least one variant is in stock, and is null when Inventory did not answer.
    public sealed record ProductDto(
        long Id,
        int CategoryId,
        string Name,
        decimal MinPrice,
        decimal MaxPrice,
        string Currency,
        string? ImageUrl,
        bool ImageIsCutout,
        bool? InStock = null);

    // A page as read from the database, where stock is not known.
    public sealed record ProductPage(CategoryDto? Category, int TotalCount, IReadOnlyList<ProductRow> Rows);

    public sealed record ProductRow(ProductDto Product, IReadOnlyList<long> VariantIds);

    public static class Errors
    {
        public static readonly Error InvalidPaging = Error.Validation(
            code: "list_product.invalid_paging",
            message: $"Page must be at least 1 and size must be from 1 to {MaxSize}.");
    }

    public interface IQueryService
    {
        // Returns null when the category does not exist.
        Task<ProductPage?> ExecuteAsync(
            Query query,
            CancellationToken cancellationToken);
    }

    public sealed class Handler(
        IQueryService queryService,
        IInventoryClient inventoryClient,
        ILogger<Handler> logger) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            // The product of both must fit in the int that the database query skips by.
            if (query.Page < 1 || query.Size is < 1 or > MaxSize || query.Page > int.MaxValue / query.Size)
                return Result<Response>.Failure(Errors.InvalidPaging);

            var page = await queryService.ExecuteAsync(query, cancellationToken);

            if (page is null)
            {
                return Result<Response>.Failure(new Error
                {
                    Code = "list_product.failed",
                    Message = "Category is not found.",
                    Type = ErrorType.NotFound
                });
            }

            var quantities = await FindQuantitiesAsync(
                [.. page.Rows.SelectMany(row => row.VariantIds)], cancellationToken);

            var products = page.Rows
                .Select(row => row.Product with
                {
                    InStock = quantities is null
                        ? null
                        : row.VariantIds.Any(id => quantities.GetValueOrDefault(id) > 0)
                })
                .ToList();

            return Result<Response>.Success(new Response(page.Category, query.Page, page.TotalCount, products));
        }

        // Returns null when stock cannot be read, whatever the reason: customers must still be able to browse.
        private async Task<IReadOnlyDictionary<long, int>?> FindQuantitiesAsync(
            IReadOnlyCollection<long> variantIds, CancellationToken cancellationToken)
        {
            try
            {
                var result = await inventoryClient.ListAvailabilityAsync(variantIds, cancellationToken);

                if (result.IsSuccess)
                    return result.Value;

                logger.LogWarning(
                    "Inventory returned {ErrorCode}. Products are listed without stock.", result.Error.Code);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Inventory did not answer. Products are listed without stock.");
            }

            return null;
        }
    }
}
