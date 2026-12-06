using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Vendora.BuildingBlocks.Messaging.EfCore.Inbox;

public sealed class InboxMessageCleaner<TDbContext>(
    IOptions<InboxOptions> configure,
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    ILogger<InboxMessageCleaner<TDbContext>> logger) : BackgroundService where TDbContext : DbContext
{
    private readonly InboxOptions _options = configure.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var utc = clock.GetUtcNow();

        var timer = new PeriodicTimer(_options.CleanPollInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<TDbContext>();

                var rows = await context.Set<InboxMessage>()
                    .Where(message => message.ProcessedAt != null
                                      && message.ReceivedAt < utc - _options.Retention)
                    .ExecuteDeleteAsync(CancellationToken.None);

                logger.LogInformation("{rows} rows be deleted.", rows);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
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