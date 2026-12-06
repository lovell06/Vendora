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
        var timer = new PeriodicTimer(_options.CleanPollInterval);

        var utc = clock.GetUtcNow();

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<TDbContext>();

                var rows = await context.Set<OutboxMessage>()
                    .Where(message => message.ProcessedAt == null
                                      && message.OccurredAt < utc - _options.Retention)
                    .ExecuteDeleteAsync(CancellationToken.None);

                logger.LogInformation("{rows} rows be deleted.", rows);
            }
            catch (OperationCanceledException) when(stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError(e, "Clean message failed.");
            }
        }
    }
}