using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Messaging.Messages;

namespace Vendora.BuildingBlocks.Messaging.EfCore.Inbox;

public sealed class InboxMessageWriter<TDbContext>(
    TDbContext context,
    ILogger<InboxMessageWriter<TDbContext>> logger,
    TimeProvider clock) 
    : IInboxMessageWriter where TDbContext : DbContext
{
    public async Task SaveAsync(InboxEnvelope envelope, CancellationToken ct)
    {
        var now = clock.GetUtcNow();

        var inboxMessage = new InboxMessage
        {
            Id = envelope.Id,
            Type = envelope.Type,
            Payload = envelope.Payload,
            ReceivedAt = now,
            Attempts = 0,
            ProcessedAt = null,
            NextAttemptAt = null,
            DeadAt = envelope.Error != null ? now : null,
            LastError = envelope.Error
        };

        context.Set<InboxMessage>().Add(inboxMessage);
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) 
            when(e is
            {
                InnerException: PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation
                }
            })
        {
            // The broker may deliver a message more than once.
            logger.LogInformation(
                "Message {MessageId} ({MessageType}) was already received. Ignored.", envelope.Id, envelope.Type);
            return;
        }

        if (envelope.Error is not null)
            logger.LogError(
                "Message {MessageId} ({MessageType}) cannot be read and will not be processed: {Reason}",
                envelope.Id, envelope.Type, envelope.Error);
    }
}