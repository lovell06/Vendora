using Vendora.Services.Inventory.Api.InventoryItems.Reservations;

namespace Vendora.Services.Inventory.Api.InventoryItems;

public static class GroupMapper
{
    public static void MapInventoryItems(this RouteGroupBuilder api)
    {
        var inventoryItems = api
            .MapGroup("/inventory-items")
            .WithTags("Inventory Items");

        inventoryItems.MapGetInventoryItemEndpoint();
        inventoryItems.MapListInventoryItemsEndpoint();
        inventoryItems.MapAdjustInventoryItemEndpoint();
        inventoryItems.MapCheckAvailabilityEndpoint();
        inventoryItems.MapReserveInventoryItemEndpoint();
        inventoryItems.MapListInventoryAdjustmentsEndpoint();
    }

    public static void MapInternalInventoryItems(this RouteGroupBuilder internalApi)
    {
        internalApi.WithTags("Internal");

        internalApi.MapListAvailabilityEndpoint();
        internalApi.MapCreateReservationEndpoint();
    }
}
