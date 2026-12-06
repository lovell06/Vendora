using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vendora.BuildingBlocks.Messaging.Abstractions;

namespace Vendora.BuildingBlocks.Messaging.EfCore.Inbox;

public sealed class InboxMessageProcessor<TDbContext>(
    IOptions<InboxOptions> configure,
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    ILogger<InboxMessageProcessor<TDbContext>> logger) : BackgroundService where TDbContext : DbContext
{
    private readonly InboxOptions _options = configure.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await ProcessNextMessageIfExistsAsync(stoppingToken))
                    await Task.Delay(_options.ProcessPollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError(e, "Inbox message processor loop failed.");
                try
                {
                    await Task.Delay(_options.RestartInterval, stoppingToken);
                }
                catch (Exception)
                {
                    break;
                }
            }
        }
    }

    private async Task<bool> ProcessNextMessageIfExistsAsync(CancellationToken stoppingToken)
    {
        var startUtc = clock.GetUtcNow();

        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TDbContext>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IIntegrationEventDispatcher>();

        await using var transaction = await context.Database.BeginTransactionAsync(stoppingToken);

        var message = await context.Set<InboxMessage>()
            .FromSql(
                $"""
                SELECT *
                FROM inbox_messages m
                WHERE m.dead_at IS NULL
                    AND m.processed_at IS NULL
                    AND (m.next_attempt_at IS NULL OR m.next_attempt_at <= {startUtc})
                ORDER BY m.received_at, m.id
                LIMIT 1
                FOR UPDATE SKIP LOCKED
                """)
            .AsNoTracking()
            .FirstOrDefaultAsync(stoppingToken);

        if (message is null)
        {
            await transaction.CommitAsync(stoppingToken);
            return false;
        }

        var attempts = message.Attempts + 1;

        try
        {
            await dispatcher.DispatchAsync(
                eventName: message.Type,
                payload: message.Payload,
                CancellationToken.None);

            await context.Set<InboxMessage>()
                .Where(m => m.Id == message.Id)
                .ExecuteUpdateAsync(
                    setPropertyCalls: setter => setter
                        .SetProperty(m => m.ProcessedAt, m => startUtc)
                        .SetProperty(m => m.Attempts, m => attempts),
                    cancellationToken: CancellationToken.None);

            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (OperationCanceledException) when(stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Connect to DBMS failed. Retry again");
            }
            
            var nextAttemptAt = startUtc.Add(
                message.Attempts >= _options.RetryDelays.Length
                    ? _options.RetryDelays[^1]
                    : _options.RetryDelays[message.Attempts]);

            await context.Set<InboxMessage>()
                .Where(m => m.Id == message.Id && m.ProcessedAt == null)
                .ExecuteUpdateAsync(
                    setPropertyCalls: setter => setter
                        .SetProperty(m => m.LastError, m => e.Message)
                        .SetProperty(m => m.NextAttemptAt, m => nextAttemptAt)
                        .SetProperty(m => m.Attempts, m => attempts)
                        .SetProperty(m => m.DeadAt, m => attempts >= _options.MaxAttempts ? startUtc : null),
                    cancellationToken: CancellationToken.None);

            logger.LogError(
                exception: e,
                message: "Process Message={id} with Type={type} failed({attempts} times). Retry at {nextAttemptAt}",
                args: [message.Id, message.Type, attempts, nextAttemptAt]);
        }

        return true;
    }
}