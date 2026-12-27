namespace Vendora.Services.Ordering.Domain.Orders;

public interface IOrderRepository
{
    Task<Order?> GetByIdempotencyKeyAsync(Guid userId, string key, CancellationToken ct);
    Task<bool> TryInsertAsync(Order order, CancellationToken ct);
    Task<Order?> GetAsync(long orderId, CancellationToken ct);
    Task<Order?> GetWithItemAsync(long orderId, CancellationToken ct);
    Task<List<Order>> ListAsync(CancellationToken ct);
    Task<List<Order>> ListWithItemAsync(CancellationToken ct);
}
