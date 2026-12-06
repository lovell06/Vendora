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

                        logger.LogError(
                            exception: e, 
                            message: "Publish Message={id} with Type={type} failed. Retry at {nextAttemptAt}", 
                            args: [message.Id, message.Type, message.NextAttemptAt]);
                    }
                    finally
                    {
                        ++message.Attempts;
                    }
                }

                await context.SaveChangesAsync(CancellationToken.None);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError(e, "Unexpected error occurred.");
            }
        }
    }
}