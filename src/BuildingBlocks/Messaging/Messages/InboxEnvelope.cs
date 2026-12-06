namespace Vendora.BuildingBlocks.Messaging.Messages;

public record InboxEnvelope(Guid Id, string Type, string Payload, string? Error);