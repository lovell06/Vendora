namespace Vendora.BuildingBlocks.Messaging.Abstractions;

public interface IInboxMessageWriter
{
    Task SaveAsync(InboxEnvelope envelope, CancellationToken ct);
}