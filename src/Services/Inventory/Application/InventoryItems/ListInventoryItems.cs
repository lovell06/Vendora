namespace Vendora.Services.Inventory.Application.InventoryItems;

public static class ListInventoryItems
{
    // Sku matches any part of the SKU. MaxAvailable keeps the items that can sell at most that many.
    public sealed record Query(int Page, int Size, string? Sku = null, int? MaxAvailable = null) : IQuery<Response>;

    public sealed record Response(IReadOnlyList<InventoryItemDto> InventoryItems, int Page, int TotalCount);

    public sealed record InventoryItemDto(
        long Id,
        long ProductId,
        long ProductVariantId,
        string Sku,
        int OnHandQuantity,
        int ReservedQuantity,
        int AvailableQuantity);

    public interface IQueryService
    {
        Task<Response> ExecuteAsync(Query query, CancellationToken cancellationToken);
    }

    public sealed class Handler(IQueryService queryService) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            if (!Paging.IsValid(query.Page, query.Size))
                return Result<Response>.Failure(Paging.Invalid);

            return Result<Response>.Success(
                await queryService.ExecuteAsync(query, cancellationToken));
        }
    }
}
