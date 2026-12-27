using System.Text.Json.Serialization;

namespace Vendora.Services.Ordering.Application.IntegrationEvents;

public sealed class OrderCancelledEvent : IIntegrationEvent
{
    public Guid Id { get ; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public required Guid UserId { get; init; }
    public required long OrderId { get; init; }
    public required string? Reason { get; init; }
    public required OrderCancelledBy CancelledBy { get; init; }
    public required IReadOnlyList<CancelledOrderItemDto> CancelledOrderItems { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter<OrderCancelledBy>))]
public enum OrderCancelledBy
{
    Customer,
    Store,
    System
}

public sealed class CancelledOrderItemDto
{
    public required long ProductVariantId { get; init; }
    public required int Quantity { get; init; }
}