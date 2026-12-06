namespace Vendora.BuildingBlocks.Messaging.Abstractions;

public interface IIntegrationEventOutbox
{
    void Add<TEvent>(TEvent @event, DateTimeOffset createdAt) where TEvent : IIntegrationEvent;
}