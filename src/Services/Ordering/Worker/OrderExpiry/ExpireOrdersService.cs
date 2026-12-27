using MediatR;
using Microsoft.Extensions.Options;
using Vendora.Services.Ordering.Application.Orders;
using Vendora.Services.Ordering.Domain.Orders;

namespace Vendora.Services.Ordering.Worker.OrderExpiry;

public sealed class ExpireOrdersService(
    IOptions<OrderExpiryOptions> configure,
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    ILogger<ExpireOrdersService> logger) : BackgroundService
{
    private const int BatchSize = 50;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly OrderExpiryOptions _options = configure.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ExpirePendingOrdersAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError(e, "Looking for expired orders failed. Next try in {Interval}.", Interval);
            }
        }
    }

    private async Task ExpirePendingOrdersAsync(CancellationToken ct)
    {
        var createdBefore = clock.GetUtcNow() - _options.PendingAfter;
        var lastId = 0L;
        List<long> ids;

        do
        {
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                // Moving past the last ID keeps orders that fail from filling every batch.
                ids = await scope.ServiceProvider.GetRequiredService<IOrderRepository>()
                    .ListIdsAsync(OrderStatus.Pending, createdBefore, lastId, BatchSize, ct);
            }

            foreach (var id in ids)
            {
                await ExpirePendingOrderAsync(id, ct);
                lastId = id;
            }
        } while (ids.Count == BatchSize);
    }

    private async Task ExpirePendingOrderAsync(long orderId, CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISender>()
                .Send(new ExpirePendingOrder.Command(orderId), ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogError(e, "Closing expired order {OrderId} failed. Next try in {Interval}.", orderId, Interval);
        }
    }
}
