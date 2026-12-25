using Vendora.Services.Inventory.Application.InventoryItems;

namespace Vendora.Services.Inventory.Api.InventoryItems.Availability;

public sealed class ListAvailabilityRequest
{
    public const string Pattern = "/availability";

    public required List<long> ProductVariantIds { get; init; }

    public ListAvailability.Query ToQuery()
    {
        return new ListAvailability.Query(ProductVariantIds);
    }
}
