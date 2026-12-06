namespace Vendora.BuildingBlocks.Messaging.Abstractions;

public interface IMessagePublisher
{
    Task PublishAsync(IntegrationMessage message, CancellationToken ct);
}