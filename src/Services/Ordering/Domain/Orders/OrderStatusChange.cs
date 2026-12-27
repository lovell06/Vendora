namespace Vendora.Services.Ordering.Domain.Orders;

public sealed class OrderStatusChange
{
    public const int MaxNoteLength = 512;

    public long Id { get; init; }
    public long OrderId { get; init; }

    // Null when the order was created.
    public OrderStatus? FromStatus { get; init; }
    public OrderStatus ToStatus { get; init; }

    // Null when the system made the change.
    public Guid? ActorId { get; init; }
    public string? Note { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
}
