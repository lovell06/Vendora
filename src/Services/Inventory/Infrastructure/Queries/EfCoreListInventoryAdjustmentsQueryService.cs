namespace Vendora.Services.Inventory.Infrastructure.Queries;

public sealed class EfCoreListInventoryAdjustmentsQueryService(ApplicationDbContext context)
    : ListInventoryAdjustments.IQueryService
{
    public async Task<ListInventoryAdjustments.Response?> ExecuteAsync(
        ListInventoryAdjustments.Query query, CancellationToken cancellationToken)
    {
        var items = context.InventoryItems.Where(item => item.ProductVariantId == query.ProductVariantId);

        if (!await items.AnyAsync(cancellationToken))
            return null;

        var adjustments = items.SelectMany(item => item.Adjustments);

        var totalCount = await adjustments.CountAsync(cancellationToken);

        var page = await adjustments
            .OrderByDescending(adjustment => adjustment.CreatedAt)
            .ThenByDescending(adjustment => adjustment.Id)
            .Skip((query.Page - 1) * query.Size)
            .Take(query.Size)
            .Select(adjustment => new ListInventoryAdjustments.AdjustmentDto(
                adjustment.Id,
                adjustment.QuantityChange,
                adjustment.Type.ToString(),
                adjustment.Reason,
                adjustment.CreatedBy,
                adjustment.OrderId,
                adjustment.CreatedAt))
            .ToListAsync(cancellationToken);

        return new ListInventoryAdjustments.Response(page, query.Page, totalCount);
    }
}
