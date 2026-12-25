using Vendora.Services.Inventory.Application.InventoryItems;

namespace Vendora.Services.Inventory.Api.InventoryItems.ListAdjustments;

public sealed class ListInventoryAdjustmentsRequest
{
    public const string Pattern = "/{productVariantId:long}/adjustments";

    public long ProductVariantId { get; init; }
    public int Page { get; init; }
    public int Size { get; init; }

    public ListInventoryAdjustments.Query ToQuery()
    {
        return new ListInventoryAdjustments.Query(
            ProductVariantId,
            Page,
            Size);
    }
}
