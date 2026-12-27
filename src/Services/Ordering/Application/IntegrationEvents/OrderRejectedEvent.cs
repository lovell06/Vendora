namespace Vendora.Services.Ordering.Application.IntegrationEvents;

public sealed record OrderRejectedEvent(Guid Id, DateTimeOffset OccurredAt, long OrderId, string Reason) : IIntegrationEvent;
