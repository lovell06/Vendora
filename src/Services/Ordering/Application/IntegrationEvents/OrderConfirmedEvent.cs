namespace Vendora.Services.Ordering.Application.IntegrationEvents;

public sealed record OrderConfirmedEvent(Guid Id, DateTimeOffset OccurredAt, long OrderId) : IIntegrationEvent;
