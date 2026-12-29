using Vendora.Services.Inventory.Application.StockReservations;

namespace Vendora.Services.Inventory.Worker.EventHandlers;

public sealed class ReleaseReservationOnOrderCancelledHandler(ISender sender)
    : IIntegrationEventHandler<OrderCancelledEvent>
{
    public async Task HandleAsync(OrderCancelledEvent @event, CancellationToken ct)
    {
        var result = await sender.Send(new ReleaseReservation.Command(@event.OrderId), ct);

        if (result.IsFailure)
            throw new Exception($"{result.Error.Code}. {result.Error.Message}");
    }
}
