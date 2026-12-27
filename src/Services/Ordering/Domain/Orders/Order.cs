namespace Vendora.Services.Ordering.Domain.Orders;

public class Order
{
    public const int MaxCustomerEmailLength = 256;
    public const int MaxIdempotencyKeyLength = 64;
    public const int MaxCarrierLength = 128;
    public const int MaxTrackingCodeLength = 64;
    public const int MaxCancelReasonLength = 512;

    // Reserved for keys assigned by the ExtendOrders migration.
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

    public static Order Place(
        Guid userId,
        string customerEmail,
        ShippingAddress shippingAddress,
        PaymentMethod paymentMethod,
        string idempotencyKey,
        OrderPricing pricing,
        DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerEmail);
        ArgumentNullException.ThrowIfNull(shippingAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);

        var order = new Order
        {
            Id = 0,
            UserId = userId,
            IdempotencyKey = idempotencyKey,
            Status = OrderStatus.Pending,
            CustomerEmail = customerEmail,
            ShippingAddress = shippingAddress,
            Subtotal = pricing.Subtotal,
            ShippingFee = pricing.ShippingFee,
            Total = pricing.Total,
            Currency = pricing.Currency,
            PaymentMethod = paymentMethod,
            PaymentStatus = PaymentStatus.Unpaid,
            CreatedAt = createdAt,
            _items = [.. pricing.Items]
        };

        order._statusHistory.Add(new OrderStatusChange
        {
            FromStatus = null,
            ToStatus = OrderStatus.Pending,
            ActorId = userId,
            OccurredAt = createdAt
        });

        return order;
    }

    public Result Confirm(DateTimeOffset confirmedAt) =>
        ChangeStatus(OrderStatus.Confirmed, OrderErrors.CannotConfirm, actorId: null, confirmedAt);

    public Result Reject(string reason, DateTimeOffset at) =>
        ChangeStatus(OrderStatus.Rejected, OrderErrors.CannotReject, actorId: null, at, reason);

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

    // Once staff prepare the order, only the store may still cancel it.
    public Result CancelByCustomer(string? reason, DateTimeOffset cancelledAt)
    {
        if (Status is not (OrderStatus.AwaitingPayment or OrderStatus.Confirmed))
            return Result.Failure(OrderErrors.CannotCancel);

        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason?.Length > MaxCancelReasonLength)
            return Result.Failure(OrderErrors.CancelReasonTooLong);

        var result = ChangeStatus(OrderStatus.Cancelled, OrderErrors.CannotCancel, UserId, cancelledAt, reason);
        if (result.IsSuccess)
            CancelReason = reason;

        return result;
    }

    // The only place that changes the status, so that every change is checked and leaves one line in the history.
    private Result ChangeStatus(
        OrderStatus to, Error notAllowed, Guid? actorId, DateTimeOffset occurredAt, string? note = null)
    {
        if (!Status.CanChangeTo(to))
            return Result.Failure(notAllowed);

        _statusHistory.Add(new OrderStatusChange
        {
            OrderId = Id,
            FromStatus = Status,
            ToStatus = to,
            ActorId = actorId,
            Note = note,
            OccurredAt = occurredAt
        });

        Status = to;
        UpdatedAt = occurredAt;

        return Result.Success();
    }
}
