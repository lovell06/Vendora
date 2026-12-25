namespace Vendora.Services.Inventory.Application.InventoryItems;

// Lets another service ask about a whole page of variants in one call.
public static class ListAvailability
{
    public const int MaxVariants = 100;

    public sealed record Query(IReadOnlyList<long> ProductVariantIds) : IQuery<Response>;

    public sealed record Response(IReadOnlyList<VariantDto> Variants);

    public sealed record VariantDto(long ProductVariantId, int AvailableQuantity);

    public static class Errors
    {
        public static readonly Error TooManyVariants = Error.Validation(
            code: "inventory_availability.too_many_variants",
            message: $"At most {MaxVariants} variants can be checked at once.");
    }

    public interface IQueryService
    {
        // Leaves out variants that have no inventory item.
        Task<IReadOnlyDictionary<long, int>> ExecuteAsync(
            IReadOnlyList<long> productVariantIds, CancellationToken cancellationToken);
    }

    public sealed class Handler(IQueryService queryService) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            if (query.ProductVariantIds.Count > MaxVariants)
                return Result<Response>.Failure(Errors.TooManyVariants);

            long[] ids = [.. query.ProductVariantIds.Distinct()];
            var quantities = await queryService.ExecuteAsync(ids, cancellationToken);

            // A new variant has no inventory item until its event arrives, so it counts as out of stock.
            return Result<Response>.Success(new Response(
                [.. ids.Select(id => new VariantDto(id, quantities.GetValueOrDefault(id)))]));
        }
    }
}
