namespace Vendora.Services.Inventory.Application.InventoryItems;

public static class ListInventoryAdjustments
{
    public sealed record Query(long ProductVariantId, int Page, int Size) : IQuery<Response>;

    public sealed record Response(IReadOnlyList<AdjustmentDto> Adjustments, int Page, int TotalCount);

    // CreatedBy is an account ID, and null when the system made the change.
    public sealed record AdjustmentDto(
        Guid Id,
        int QuantityChange,
        string Type,
        string Reason,
        Guid? CreatedBy,
        long? OrderId,
        DateTimeOffset CreatedAt);

    public static class Errors
    {
        public static readonly Error NotFound = Error.NotFound(
            code: "inventory_adjustments.item_not_found",
            message: "Inventory item is not found.");
    }

    public interface IQueryService
    {
        // Returns null when the variant has no inventory item.
        Task<Response?> ExecuteAsync(Query query, CancellationToken cancellationToken);
    }

    public sealed class Handler(IQueryService queryService) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            if (!Paging.IsValid(query.Page, query.Size))
                return Result<Response>.Failure(Paging.Invalid);

            var response = await queryService.ExecuteAsync(query, cancellationToken);

            return response is null
                ? Result<Response>.Failure(Errors.NotFound)
                : Result<Response>.Success(response);
        }
    }
}
