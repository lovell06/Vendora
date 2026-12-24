using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Messaging.Messages;

namespace Vendora.BuildingBlocks.Messaging.EfCore.Outbox;

public sealed class OutboxMessagePublisher<TDbContext>(
    IOptions<OutboxOptions> configure,
    IMessagePublisher publisher,
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxMessagePublisher<TDbContext>> logger,
    TimeProvider clock) : BackgroundService where TDbContext : DbContext
{
    private readonly OutboxOptions _options = configure.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var timer = new PeriodicTimer(_options.PublishPollInterval);
        var maxRetryDelay = _options.RetryDelays[^1];

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = clock.GetUtcNow();
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<TDbContext>();

                var messages = await context.Set<OutboxMessage>()
                    .FromSql(
                        $"""
                         SELECT * 
                         FROM outbox_messages o
                         WHERE o.processed_at IS NULL
                            AND (o.next_attempt_at IS NULL OR o.next_attempt_at <= {now})
                         ORDER BY o.occurred_at
                         LIMIT {_options.BatchSize}
                         FOR UPDATE SKIP LOCKED
                         """)
                    .ToListAsync(stoppingToken);

                var failedCount = 0;
                Exception? lastException = null;

                foreach (var message in messages)
                {
                    try
                    {
                        await publisher.PublishAsync(
                            message: new IntegrationMessage
                            {
                                Id = message.Id,
                                Payload = message.Payload,
                                Type = message.Type
                            },
                            ct: CancellationToken.None);

                        message.ProcessedAt = now;
                    }
                    catch (Exception e)
                    {
                        message.LastError = e.Message;
                        message.ProcessedAt = null;
                        
                        message.NextAttemptAt = now.Add(
                            message.Attempts >= _options.RetryDelays.Length
                                ? maxRetryDelay
                                : _options.RetryDelays[message.Attempts]);

                        ++failedCount;
                        lastException = e;
                    }
                    finally
                    {
                        ++message.Attempts;
                    }

                    if (message.ProcessedAt is null && message.Attempts >= _options.WarnAfterAttempts)
                    {
                        logger.LogWarning(
                            "Outbox message {MessageId} ({MessageType}) is still not published after {Attempts} attempts.",
                            message.Id, message.Type, message.Attempts);
                    }
                }

                await context.SaveChangesAsync(CancellationToken.None);

                // One entry per batch: when the broker is down, every message fails for the same reason.
                // Each message keeps its own error in last_error.
                if (failedCount > 0)
                    logger.LogError(
                        lastException, "Publishing {FailedCount} of {Count} outbox messages failed. They will be retried.",
                        failedCount, messages.Count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError(
                    e, "Reading or updating outbox messages failed. Next try in {Interval}.", _options.PublishPollInterval);
            }
        }
    }
}