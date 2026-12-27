namespace Vendora.Services.Ordering.Domain.Orders;

public interface IOrderRepository
{
    Task<Order?> GetByIdempotencyKeyAsync(Guid userId, string key, CancellationToken ct);
    Task<bool> TryInsertAsync(Order order, CancellationToken ct);
    Task<Order?> GetAsync(long orderId, CancellationToken ct);
    Task<Order?> GetWithItemAsync(long orderId, CancellationToken ct);

    // Locks the order until the transaction ends. Null when it does not exist or is already locked.
    Task<Order?> TryGetForUpdateAsync(long orderId, CancellationToken ct);

    // Lowest ID first, starting after the given one.
    Task<List<long>> ListIdsAsync(
        OrderStatus status, DateTimeOffset createdBefore, long afterId, int limit, CancellationToken ct);

    Task<List<Order>> ListAsync(CancellationToken ct);
    Task<List<Order>> ListWithItemAsync(CancellationToken ct);
}
