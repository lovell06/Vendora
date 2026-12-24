using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.BuildingBlocks.Messaging.EfCore.Inbox;
using Vendora.BuildingBlocks.Messaging.EfCore.Outbox;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Inventory.Infrastructure.Persistence;
using OrderingDbContext = Vendora.Services.Ordering.Infrastructure.Persistence.ApplicationDbContext;

namespace Vendora.IntegrationTests.Messaging;

public sealed class MessageCleanerTests(PostgresServer postgres)
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);
    private static readonly DateTimeOffset Start = new(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Old = Start - TimeSpan.FromDays(30);
    private static readonly DateTimeOffset Recent = Start - TimeSpan.FromDays(1);

    private readonly FakeTimeProvider _clock = new(Start);

    [Fact]
    public async Task Outbox_deletes_only_messages_published_before_the_retention_period()
    {
        await using var provider = await CreateProviderAsync<OrderingDbContext>(
            services => services.AddOutboxMessageCleaner<OrderingDbContext>());

        var oldPublished = NewOutboxMessage(occurredAt: Old, processedAt: Old);
        var recentPublished = NewOutboxMessage(occurredAt: Recent, processedAt: Recent);
        var publishedLate = NewOutboxMessage(occurredAt: Old, processedAt: Recent);
        var oldUnpublished = NewOutboxMessage(occurredAt: Old, processedAt: null);
        var recentUnpublished = NewOutboxMessage(occurredAt: Recent, processedAt: null);

        await SaveAsync<OrderingDbContext>(
            provider, oldPublished, recentPublished, publishedLate, oldUnpublished, recentUnpublished);

        await using var cleaner = await StartCleanerAsync(provider);

        await AdvanceUntilAsync(async () => !(await OutboxIdsAsync(provider)).Contains(oldPublished.Id));
        AssertSameIds(
            [recentPublished.Id, publishedLate.Id, oldUnpublished.Id, recentUnpublished.Id],
            await OutboxIdsAsync(provider));

        // The threshold has to move with the clock, not stay at the time the worker started.
        _clock.Advance(Retention);

        await AdvanceUntilAsync(async () => (await OutboxIdsAsync(provider)).Count == 2);
        AssertSameIds([oldUnpublished.Id, recentUnpublished.Id], await OutboxIdsAsync(provider));
    }

    [Fact]
    public async Task Inbox_deletes_only_processed_messages_received_before_the_retention_period()
    {
        await using var provider = await CreateProviderAsync<ApplicationDbContext>(
            services => services.AddInboxMessageCleaner<ApplicationDbContext>());

        var oldProcessed = NewInboxMessage(receivedAt: Old, processedAt: Old);
        var recentProcessed = NewInboxMessage(receivedAt: Recent, processedAt: Recent);
        var oldDead = NewInboxMessage(receivedAt: Old, processedAt: null, deadAt: Old);

        await SaveAsync<ApplicationDbContext>(provider, oldProcessed, recentProcessed, oldDead);

        await using var cleaner = await StartCleanerAsync(provider);

        await AdvanceUntilAsync(async () => !(await InboxIdsAsync(provider)).Contains(oldProcessed.Id));
        AssertSameIds([recentProcessed.Id, oldDead.Id], await InboxIdsAsync(provider));

        _clock.Advance(Retention);

        await AdvanceUntilAsync(async () => (await InboxIdsAsync(provider)).Count == 1);
        AssertSameIds([oldDead.Id], await InboxIdsAsync(provider));
    }

    private async Task<ServiceProvider> CreateProviderAsync<TDbContext>(Action<IServiceCollection> addCleaner)
        where TDbContext : DbContext
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await postgres.CreateDatabaseAsync(ct);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddDbContext<TDbContext>(options => options.UseNpgsql(connectionString));
        services.Configure<OutboxOptions>(options =>
        {
            options.CleanPollInterval = Interval;
            options.Retention = Retention;
        });
        services.Configure<InboxOptions>(options =>
        {
            options.CleanPollInterval = Interval;
            options.Retention = Retention;
        });
        addCleaner(services);

        var provider = services.BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TDbContext>().Database.MigrateAsync(ct);

        return provider;
    }

    private static async Task SaveAsync<TDbContext>(IServiceProvider provider, params object[] messages)
        where TDbContext : DbContext
    {
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TDbContext>();

        context.AddRange(messages);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<RunningService> StartCleanerAsync(IServiceProvider provider)
    {
        var service = provider.GetServices<IHostedService>().Single();
        await service.StartAsync(TestContext.Current.CancellationToken);

        return new RunningService(service);
    }

    // The cleaner creates its timer on another thread, so one tick could be missed: keep ticking until it reacts.
    private async Task AdvanceUntilAsync(Func<Task<bool>> condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            _clock.Advance(Interval);
            await Task.Delay(50, TestContext.Current.CancellationToken);

            if (await condition())
                return;
        }

        Assert.Fail("The cleaner did not delete the expected messages.");
    }

    private static async Task<List<Guid>> OutboxIdsAsync(IServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<OrderingDbContext>().Set<OutboxMessage>()
            .Select(message => message.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<List<Guid>> InboxIdsAsync(IServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Set<InboxMessage>()
            .Select(message => message.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private static void AssertSameIds(IEnumerable<Guid> expected, IEnumerable<Guid> actual) =>
        Assert.Equal(expected.Order(), actual.Order());

    private static OutboxMessage NewOutboxMessage(DateTimeOffset occurredAt, DateTimeOffset? processedAt) => new()
    {
        Id = Guid.NewGuid(),
        Type = "test.event",
        Payload = "{}",
        OccurredAt = occurredAt,
        ProcessedAt = processedAt
    };

    private static InboxMessage NewInboxMessage(
        DateTimeOffset receivedAt,
        DateTimeOffset? processedAt,
        DateTimeOffset? deadAt = null) => new()
    {
        Id = Guid.NewGuid(),
        Type = "test.event",
        Payload = "{}",
        ReceivedAt = receivedAt,
        ProcessedAt = processedAt,
        DeadAt = deadAt
    };

    private sealed class RunningService(IHostedService service) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() => await service.StopAsync(CancellationToken.None);
    }
}
