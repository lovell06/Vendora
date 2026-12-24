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
        using var timer = new PeriodicTimer(_options.CleanPollInterval, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<TDbContext>();

                var threshold = clock.GetUtcNow() - _options.Retention;

                var rows = await context.Set<InboxMessage>()
                    .Where(message => message.ProcessedAt != null
                                      && message.ReceivedAt < threshold)
                    .ExecuteDeleteAsync(CancellationToken.None);

                if (rows > 0)
                    logger.LogInformation(
                        "Deleted {Count} processed inbox messages received more than {Retention} ago.", rows, _options.Retention);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError(
                    e, "Cleaning inbox messages failed. Next try in {Interval}.", _options.CleanPollInterval);
            }
        }
    }
}