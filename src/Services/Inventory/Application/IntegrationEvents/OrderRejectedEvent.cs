namespace Vendora.Services.Inventory.Application.IntegrationEvents;

public sealed class OrderRejectedEvent : IIntegrationEvent
{
    public Guid Id { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public required long OrderId { get; init; }
    public required string Reason { get; init; }
}
