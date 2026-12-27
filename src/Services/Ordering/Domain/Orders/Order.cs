namespace Vendora.Services.Ordering.Domain.Orders;

public class Order
{
    public const int MaxCustomerEmailLength = 256;
    public const int MaxIdempotencyKeyLength = 64;
    public const int MaxCarrierLength = 128;
    public const int MaxTrackingCodeLength = 64;
    public const int MaxCancelReasonLength = 512;

    // Marks orders without an address and an email. The ExtendOrders migration gave the same prefix to older orders.
    public const string LegacyIdempotencyKeyPrefix = "legacy-";

    public long Id { get; init; }
    public Guid UserId { get; init; }
    public required string IdempotencyKey { get; init; }
    public OrderStatus Status { get; private set; }

    // Both are null only for legacy orders.
    public string? CustomerEmail { get; init; }
    public ShippingAddress? ShippingAddress { get; init; }

    // Fixed when the order is placed, never added up again from the items.
    public decimal Subtotal { get; init; }
    public decimal ShippingFee { get; init; }
    public decimal Total { get; init; }
    public required string Currency { get; init; }

    public PaymentMethod PaymentMethod { get; init; }
    public PaymentStatus PaymentStatus { get; private set; }
    public DateTimeOffset? PaymentExpiresAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    public string? Carrier { get; private set; }
    public string? TrackingCode { get; private set; }
    public string? CancelReason { get; private set; }

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    public uint Version { get; init; }

    private List<OrderItem> _items = [];
    public IReadOnlyList<OrderItem> Items => _items;

    private readonly List<OrderStatusChange> _statusHistory = [];
    public IReadOnlyList<OrderStatusChange> StatusHistory => _statusHistory;

    private Order()
    {
    }

    public static Result<Order> Place(
        Guid userId,
        string customerEmail,
        ShippingAddress shippingAddress,
        PaymentMethod paymentMethod,
        string idempotencyKey,
        List<OrderItem> items,
        decimal shippingFee,
        string currency,
        DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerEmail);
        ArgumentNullException.ThrowIfNull(shippingAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        ArgumentOutOfRangeException.ThrowIfNegative(shippingFee);

        return Create(
            userId, customerEmail, shippingAddress, paymentMethod, idempotencyKey, items, shippingFee, currency, createdAt);
    }

    // For the current checkout, which does not ask for an address yet. Goes away when it does.
    public static Result<Order> PlaceLegacy(
        Guid userId,
        List<OrderItem> items,
        string currency,
        DateTimeOffset createdAt)
    {
        return Create(
            userId,
            customerEmail: null,
            shippingAddress: null,
            PaymentMethod.Cod,
            idempotencyKey: $"{LegacyIdempotencyKeyPrefix}{Guid.CreateVersion7():N}",
            items,
            shippingFee: 0,
            currency,
            createdAt);
    }

    private static Result<Order> Create(
        Guid userId,
        string? customerEmail,
        ShippingAddress? shippingAddress,
        PaymentMethod paymentMethod,
        string idempotencyKey,
        List<OrderItem> items,
        decimal shippingFee,
        string currency,
        DateTimeOffset createdAt)
    {
        if (items.Count == 0)
            return Result<Order>.Failure(OrderErrors.EmptyItems);

        var subtotal = items.Sum(item => item.SubTotal);

        var order = new Order
        {
            Id = 0,
            UserId = userId,
            IdempotencyKey = idempotencyKey,
            Status = OrderStatus.Pending,
            CustomerEmail = customerEmail,
            ShippingAddress = shippingAddress,
            Subtotal = subtotal,
            ShippingFee = shippingFee,
            Total = subtotal + shippingFee,
            Currency = currency,
            PaymentMethod = paymentMethod,
            PaymentStatus = PaymentStatus.Unpaid,
            CreatedAt = createdAt,
            _items = items
        };

        order._statusHistory.Add(new OrderStatusChange
        {
            FromStatus = null,
            ToStatus = OrderStatus.Pending,
            ActorId = userId,
            OccurredAt = createdAt
        });

        return Result<Order>.Success(order);
    }

    public Result Confirm(DateTimeOffset confirmedAt) =>
        ChangeStatus(OrderStatus.Confirmed, OrderErrors.CannotConfirm, actorId: null, confirmedAt);

    public Result Reject(DateTimeOffset rejectedAt) =>
        ChangeStatus(OrderStatus.Rejected, OrderErrors.CannotReject, actorId: null, rejectedAt);

    public Result Prepare(Guid actorId, DateTimeOffset preparedAt) =>
        ChangeStatus(OrderStatus.Preparing, OrderErrors.CannotPrepare, actorId, preparedAt);

    public Result Deliver(Guid actorId, DateTimeOffset deliveredAt) =>
        ChangeStatus(OrderStatus.Delivering, OrderErrors.CannotDelivery, actorId, deliveredAt);

    public Result Complete(Guid actorId, DateTimeOffset completedAt)
    {
        var result = ChangeStatus(OrderStatus.Completed, OrderErrors.CannotComplete, actorId, completedAt);

        // The customer pays the courier on delivery.
        if (result.IsSuccess && PaymentMethod is PaymentMethod.Cod)
        {
            PaymentStatus = PaymentStatus.Paid;
            PaidAt = completedAt;
        }

        return result;
    }

    public Result Cancel(Guid actorId, DateTimeOffset cancelledAt) =>
        ChangeStatus(OrderStatus.Cancelled, OrderErrors.CannotCancel, actorId, cancelledAt);

    // The only place that changes the status, so that every change is checked and leaves one line in the history.
    private Result ChangeStatus(OrderStatus to, Error notAllowed, Guid? actorId, DateTimeOffset occurredAt)
    {
        if (!Status.CanChangeTo(to))
            return Result.Failure(notAllowed);

        _statusHistory.Add(new OrderStatusChange
        {
            OrderId = Id,
            FromStatus = Status,
            ToStatus = to,
            ActorId = actorId,
            OccurredAt = occurredAt
        });

        Status = to;
        UpdatedAt = occurredAt;

        return Result.Success();
    }
}
