namespace Vendora.BuildingBlocks.Messaging.Abstractions;

public interface IIntegrationEventDispatcher
{
    Task DispatchAsync(
        string eventName,
        string payload,
        CancellationToken ct);
}