using Vendora.BuildingBlocks.Cqrs;
using Vendora.Services.Inventory.Application.StockReservations;
using Vendora.Services.Inventory.Domain.StockReservations;

namespace Vendora.Services.Inventory.Worker.EventHandlers;

public sealed class ReleaseStockOnOrderCancelledHandler(ISender sender, IStockReservationRepository reservations)
    : IIntegrationEventHandler<OrderCancelledEvent>
{
    public async Task HandleAsync(OrderCancelledEvent @event, CancellationToken ct)
    {
        // Remove the item-based fallback once all legacy orders are gone.
        ICommand cmd = await reservations.ExistsAsync(@event.OrderId, ct)
            ? new ReleaseReservation.Command(@event.OrderId)
            : new ReleaseStock.Command([.. @event.CancelledOrderItems.Select(
                item => new ReleaseStock.ItemDto(item.ProductVariantId, item.Quantity))]);

        var result = await sender.Send(cmd, ct);

        if (result.IsFailure)
            throw new Exception($"{result.Error.Code}. {result.Error.Message}");
    }
}
