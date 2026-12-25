namespace Vendora.Services.Inventory.Infrastructure.Queries;

public sealed class EfCoreListAvailabilityQueryService(ApplicationDbContext context) : ListAvailability.IQueryService
{
    public async Task<IReadOnlyDictionary<long, int>> ExecuteAsync(
        IReadOnlyList<long> productVariantIds, CancellationToken cancellationToken)
    {
        return await context.InventoryItems
            .Where(item => productVariantIds.Contains(item.ProductVariantId))
            .ToDictionaryAsync(
                item => item.ProductVariantId,
                item => item.AvailableQuantity,
                cancellationToken);
    }
}
