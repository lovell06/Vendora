namespace Vendora.Services.Ordering.Application.Abstractions.Clients;

public interface IInventoryServiceClient
{
    Task<Result> ReserveAsync(long orderId, IReadOnlyList<OrderItem> orderItems, CancellationToken ct);
}
