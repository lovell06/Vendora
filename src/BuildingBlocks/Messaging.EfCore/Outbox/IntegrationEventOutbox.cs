using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vendora.BuildingBlocks.Messaging.Abstractions;

namespace Vendora.BuildingBlocks.Messaging.EfCore.Outbox;

public sealed class IntegrationEventOutbox<TDbContext>(
    TDbContext context,
    IEventTypeRegistry registry) : IIntegrationEventOutbox 
    where TDbContext : DbContext
{
    public void Add<TEvent>(TEvent @event, DateTimeOffset createdAt) where TEvent : IIntegrationEvent
    {
        var id = Guid.CreateVersion7();
        var type = registry[typeof(TEvent)];
        var payload = JsonSerializer.Serialize(@event);

        var outbox = new OutboxMessage
        {
            Id = id,
            Type = type,
            Payload = payload,
            OccurredAt = createdAt,
            Attempts = 0,
            ProcessedAt = null,
            NextAttemptAt = null,
            LastError = null
        };

        context.Set<OutboxMessage>().Add(outbox);
    }
}