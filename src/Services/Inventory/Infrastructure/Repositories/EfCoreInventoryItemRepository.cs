namespace Vendora.Services.Inventory.Infrastructure.Repositories;

public sealed class EfCoreInventoryItemRepository(ApplicationDbContext context) : IInventoryItemRepository
{
    public Task<List<InventoryItem>> ListForUpdateAsync(long[] productVariantIds, CancellationToken cancellationToken)
    {
        // Match the primary key order EF uses when updating stock.
        return context.InventoryItems
            .FromSql($"""
                SELECT *, xmin
                FROM inventory_items
                WHERE product_variant_id = ANY ({productVariantIds})
                ORDER BY id
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<InventoryItem>> ListAsync(IReadOnlyList<long> productVariantIds, CancellationToken cancellation)
    {
        return await context.InventoryItems
            .Where(item => productVariantIds.Contains(item.ProductVariantId))
            .ToListAsync(cancellation);
    }

    public void Add(InventoryItem item)
    {
        context.InventoryItems.Add(item);
    }

    public async Task<bool> ExistsByProductVariantId(long variantId, CancellationToken cancellationToken)
    {
        return await context.InventoryItems
            .AnyAsync(
                item => item.ProductVariantId == variantId, 
                cancellationToken);
    }

    public async Task<InventoryItem?> GetAsync(long inventoryItemId, CancellationToken cancellationToken)
    {
        return await context.InventoryItems
            .SingleOrDefaultAsync(item => item.Id == inventoryItemId, cancellationToken);
    }

    public async Task<List<InventoryItem>> ListAsync(CancellationToken cancellationToken)
    {
        return await context.InventoryItems.ToListAsync(cancellationToken);
    }
}
