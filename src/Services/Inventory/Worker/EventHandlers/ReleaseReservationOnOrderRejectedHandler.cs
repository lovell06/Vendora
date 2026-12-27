using Vendora.Services.Inventory.Application.StockReservations;

namespace Vendora.Services.Inventory.Worker.EventHandlers;

public sealed class ReleaseReservationOnOrderRejectedHandler(ISender sender)
    : IIntegrationEventHandler<OrderRejectedEvent>
{
    public async Task HandleAsync(OrderRejectedEvent @event, CancellationToken ct)
    {
        var result = await sender.Send(new ReleaseReservation.Command(@event.OrderId), ct);

        if (result.IsFailure)
            throw new Exception($"{result.Error.Code}. {result.Error.Message}");
    }
}
