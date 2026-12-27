namespace Vendora.Services.Ordering.Domain.Orders;

public enum OrderStatus
{
    Pending,
    AwaitingPayment,
    Rejected,
    Confirmed,
    Preparing,
    Delivering,
    Completed,
    Cancelled,
    Returned
}

public static class OrderStatusTransitions
{
    // Every change an order can make. A status that is not a key here is final.
    private static readonly Dictionary<OrderStatus, OrderStatus[]> Allowed = new()
    {
        [OrderStatus.Pending] = [OrderStatus.Confirmed, OrderStatus.AwaitingPayment, OrderStatus.Rejected],
        [OrderStatus.AwaitingPayment] = [OrderStatus.Confirmed, OrderStatus.Cancelled],
        [OrderStatus.Confirmed] = [OrderStatus.Preparing, OrderStatus.Cancelled],
        [OrderStatus.Preparing] = [OrderStatus.Delivering, OrderStatus.Cancelled],
        [OrderStatus.Delivering] = [OrderStatus.Completed, OrderStatus.Returned]
    };

    public static bool CanChangeTo(this OrderStatus from, OrderStatus to) =>
        Allowed.TryGetValue(from, out var next) && next.Contains(to);
}
