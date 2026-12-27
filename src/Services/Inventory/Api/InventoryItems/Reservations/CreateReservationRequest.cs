using Vendora.Services.Inventory.Application.StockReservations;

namespace Vendora.Services.Inventory.Api.InventoryItems.Reservations;

public sealed class CreateReservationRequest
{
    public const string Pattern = "/reservations";

    public long OrderId { get; init; }
    public IReadOnlyList<CreateReservation.ItemDto>? Items { get; init; }

    public CreateReservation.Command ToCommand() => new(OrderId, Items ?? []);
}
