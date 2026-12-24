using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Vendora.BuildingBlocks.Messaging.EfCore.Outbox;

public sealed class OutboxMessageCleaner<TDbContext>(
    IOptions<OutboxOptions> configure,
    TimeProvider clock,
    ILogger<OutboxMessageCleaner<TDbContext>> logger,
    IServiceScopeFactory scopeFactory) : BackgroundService where TDbContext : DbContext
{
    private readonly OutboxOptions _options = configure.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_options.CleanPollInterval, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<TDbContext>();

                var threshold = clock.GetUtcNow() - _options.Retention;

                // Unpublished messages must survive no matter how old they are.
                var rows = await context.Set<OutboxMessage>()
                    .Where(message => message.ProcessedAt != null
                                      && message.ProcessedAt < threshold)
                    .ExecuteDeleteAsync(CancellationToken.None);

                if (rows > 0)
                    logger.LogInformation(
                        "Deleted {Count} outbox messages published more than {Retention} ago.", rows, _options.Retention);
            }
            catch (OperationCanceledException) when(stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError(
                    e, "Cleaning outbox messages failed. Next try in {Interval}.", _options.CleanPollInterval);
            }
        }
    }
}