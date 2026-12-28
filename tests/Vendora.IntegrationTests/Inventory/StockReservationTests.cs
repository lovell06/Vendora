using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Vendora.BuildingBlocks.Cqrs;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Results;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Inventory.Application;
using Vendora.Services.Inventory.Application.InventoryItems;
using Vendora.Services.Inventory.Application.StockReservations;
using Vendora.Services.Inventory.Domain.InventoryItems;
using Vendora.Services.Inventory.Domain.StockReservations;
using Vendora.Services.Inventory.Infrastructure;
using Vendora.Services.Inventory.Infrastructure.Persistence;
using Vendora.Services.Inventory.Worker;

namespace Vendora.IntegrationTests.Inventory;

public sealed class StockReservationTests(PostgresServer postgres) : IAsyncLifetime
{
    private ServiceProvider _services = null!;
    private DbContextOptions<ApplicationDbContext> _options = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        // Do not leave twenty idle connections per test on the shared server.
        var connectionString = new NpgsqlConnectionStringBuilder(await postgres.CreateDatabaseAsync(Ct))
        {
            Pooling = false
        }.ConnectionString;
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connectionString).Options;
        await using var context = NewContext();
        await context.Database.MigrateAsync(Ct);

        var configuration = new ConfigurationManager { ["ConnectionStrings:Postgres"] = connectionString };
        _services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddLogging()
            .AddApplicationLayer()
            .AddInfrastructureLayer(configuration)
            .AddWorkerLayer()
            .BuildServiceProvider(validateScopes: true);
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    [Theory]
    [InlineData(20, 5)]
    [InlineData(2, 1)]
    public async Task Concurrent_orders_reserve_every_available_unit_and_only_report_shortages(int orders, int units)
    {
        await StockAsync(10, units);

        var results = await TogetherAsync(orders, id => ReserveAsync(id, [new(10, 1)]));

        Assert.Equal(units, results.Count(result => result.IsSuccess));
        Assert.All(results.Where(result => result.IsFailure),
            result => Assert.Equal("inventory_item.insufficient_available_stock", result.Error.Code));

        await AssertReservedAsync(units);
        await using var context = NewContext();
        var reservations = await context.StockReservations.Include(r => r.Items).OrderBy(r => r.OrderId).ToListAsync(Ct);
        Assert.Equal(units, reservations.Count);
        Assert.Equal(Enumerable.Range(1, orders).Where(id => results[id - 1].IsSuccess).Select(id => (long)id),
            reservations.Select(r => r.OrderId));
        Assert.All(reservations, reservation =>
        {
            Assert.Equal(StockReservationStatus.Active, reservation.Status);
            Assert.Equal(1, Assert.Single(reservation.Items).Quantity);
        });
    }

    [Fact]
    public async Task Opposite_item_orders_do_not_deadlock()
    {
        await StockAsync(20, 20);
        await StockAsync(10, 40);

        var results = await TogetherAsync(20, id => id % 2 == 0
            ? ReserveAsync(id, [new(10, 2), new(20, 1)])
            : ReserveAsync(id, [new(20, 1), new(10, 2)]));

        Assert.All(results, result => Assert.True(result.IsSuccess));
        await AssertReservedAsync(40, 20);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Identical_requests_for_one_order_reserve_only_once(bool parallel)
    {
        await StockAsync(10, 2);
        var results = parallel
            ? await TogetherAsync(2, _ => ReserveAsync(1, [new(10, 2)]))
            : new[] { await ReserveAsync(1, [new(10, 2)]), await ReserveAsync(1, [new(10, 2)]) };

        Assert.All(results, result => Assert.True(result.IsSuccess));
        await AssertReservedAsync(2);
        await using var context = NewContext();
        Assert.Single(await context.StockReservations.ToListAsync(Ct));
    }

    [Fact]
    public async Task Reusing_an_order_with_different_items_or_quantities_is_a_conflict()
    {
        await StockAsync(10, 5);
        await StockAsync(20, 5);
        Assert.True((await ReserveAsync(1, [new(10, 2)])).IsSuccess);

        Assert.Equal("stock_reservation.items_differ", (await ReserveAsync(1, [new(20, 2)])).Error.Code);
        Assert.Equal("stock_reservation.items_differ", (await ReserveAsync(1, [new(10, 3)])).Error.Code);
        Assert.Equal("stock_reservation.items_differ", (await ReserveAsync(1, [new(10, 2), new(20, 1)])).Error.Code);

        await AssertReservedAsync(2, 0);
    }

    [Fact]
    public async Task A_shortage_rolls_back_the_entire_order_and_allows_retry_after_restocking()
    {
        await StockAsync(10, 5);
        await StockAsync(20, 1);

        var result = await ReserveAsync(1, [new(10, 3), new(20, 2)]);

        Assert.Equal("inventory_item.insufficient_available_stock", result.Error.Code);
        await AssertReservedAsync(0, 0);
        await using var context = NewContext();
        Assert.False(await context.StockReservations.AnyAsync(Ct));
        Assert.False(await context.Set<StockReservationItem>().AnyAsync(Ct));

        await StockAsync(20, 1);
        Assert.True((await ReserveAsync(1, [new(10, 3), new(20, 2)])).IsSuccess);
        await AssertReservedAsync(3, 2);
    }

    [Fact]
    public async Task Duplicate_lines_are_combined_after_validation_and_without_integer_overflow()
    {
        await StockAsync(10, int.MaxValue);
        await StockAsync(20, 3);

        Assert.Equal("inventory_item.invalid_quantity",
            (await ReserveAsync(1, [new(10, 3), new(10, -1)])).Error.Code);
        Assert.Equal("inventory_item.insufficient_available_stock",
            (await ReserveAsync(2, [new(10, int.MaxValue), new(10, 1)])).Error.Code);
        await AssertReservedAsync(0, 0);
        await using var context = NewContext();
        Assert.False(await context.StockReservations.AnyAsync(Ct));

        Assert.True((await ReserveAsync(3, [new(10, 2), new(20, 1), new(10, 3)])).IsSuccess);
        Assert.True((await ReserveAsync(3, [new(20, 1), new(10, 5)])).IsSuccess);

        await AssertReservedAsync(5, 1);
        var reservation = await context.StockReservations.Include(r => r.Items).SingleAsync(Ct);
        Assert.Equal([(10L, 5), (20L, 1)], reservation.Items.OrderBy(i => i.ProductVariantId)
            .Select(i => (i.ProductVariantId, i.Quantity)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Releasing_twice_does_not_take_stock_from_another_order(bool parallel)
    {
        await StockAsync(10, 5);
        await StockAsync(20, 5);
        Assert.True((await ReserveAsync(1, [new(10, 2), new(20, 1)])).IsSuccess);
        Assert.True((await ReserveAsync(2, [new(10, 3), new(20, 4)])).IsSuccess);

        var results = parallel
            ? await TogetherAsync(2, _ => ReleaseAsync(1))
            : new[] { await ReleaseAsync(1), await ReleaseAsync(1) };

        Assert.All(results, result => Assert.True(result.IsSuccess));
        await AssertReservedAsync(3, 4);
        await using var context = NewContext();
        var released = await context.StockReservations.Include(r => r.Items).SingleAsync(r => r.OrderId == 1, Ct);
        Assert.Equal(StockReservationStatus.Released, released.Status);
        Assert.NotNull(released.UpdatedAt);
        Assert.Equal(2, released.Items.Count);
        var other = await context.StockReservations.SingleAsync(r => r.OrderId == 2, Ct);
        Assert.Equal(StockReservationStatus.Active, other.Status);
    }

    [Fact]
    public async Task An_early_release_prevents_a_late_reservation()
    {
        await StockAsync(10, 3);
        Assert.True((await ReleaseAsync(1)).IsSuccess);

        Assert.Equal("stock_reservation.closed", (await ReserveAsync(1, [new(10, 1)])).Error.Code);

        await AssertReservedAsync(0);
        await using var context = NewContext();
        var reservation = await context.StockReservations.Include(r => r.Items).SingleAsync(Ct);
        Assert.Equal(StockReservationStatus.Released, reservation.Status);
        Assert.Empty(reservation.Items);
    }

    [Fact]
    public async Task Concurrent_reserve_and_release_always_leave_one_closed_reservation_and_no_hold()
    {
        await StockAsync(10, 3);

        var results = await TogetherAsync(2, id => id == 1 ? ReserveAsync(1, [new(10, 2)]) : ReleaseAsync(1));

        if (results[0].IsFailure)
            Assert.Equal("stock_reservation.closed", results[0].Error.Code);
        Assert.True(results[1].IsSuccess);
        await AssertReservedAsync(0);
        await using var context = NewContext();
        var reservation = await context.StockReservations.Include(r => r.Items).SingleAsync(Ct);
        Assert.Equal(StockReservationStatus.Released, reservation.Status);
        Assert.Equal(results[0].IsSuccess ? 1 : 0, reservation.Items.Count);
    }

    [Theory]
    [InlineData("Committed")]
    [InlineData("Returned")]
    public async Task Release_ignores_a_committed_or_returned_reservation(string status)
    {
        await StockAsync(10, 3);
        Assert.True((await ReserveAsync(1, [new(10, 2)])).IsSuccess);
        await using var context = NewContext();
        await context.Database.ExecuteSqlAsync($"UPDATE stock_reservations SET status = {status} WHERE order_id = 1", Ct);

        Assert.True((await ReleaseAsync(1)).IsSuccess);

        await AssertReservedAsync(2);
        Assert.Equal(status, (await context.StockReservations.SingleAsync(Ct)).Status.ToString());
        Assert.Equal("stock_reservation.closed", (await ReserveAsync(1, [new(10, 2)])).Error.Code);
    }

    [Fact]
    public async Task Rejection_releases_the_order_and_rolls_back_with_the_inbox()
    {
        await StockAsync(10, 3);
        Assert.True((await ReserveAsync(1, [new(10, 2)])).IsSuccess);
        var rejected = new { Id = Guid.NewGuid(), OccurredAt = DateTimeOffset.UnixEpoch, OrderId = 1, Reason = "Timeout" };

        await DispatchAsync("ordering.order-rejected", rejected, rollback: true);
        await AssertReservedAsync(2);
        await DispatchAsync("ordering.order-rejected", rejected);

        await AssertReservedAsync(0);
        await using var context = NewContext();
        Assert.Equal(StockReservationStatus.Released, (await context.StockReservations.SingleAsync(Ct)).Status);
    }

    [Fact]
    public async Task Rejection_of_an_order_that_never_held_stock_closes_it()
    {
        await StockAsync(10, 3);

        await DispatchAsync("ordering.order-rejected",
            new { Id = Guid.NewGuid(), OccurredAt = DateTimeOffset.UnixEpoch, OrderId = 1, Reason = "placing_order.timed_out" });

        await using var context = NewContext();
        Assert.Equal(StockReservationStatus.Released, (await context.StockReservations.SingleAsync(Ct)).Status);
        Assert.Equal("stock_reservation.closed", (await ReserveAsync(1, [new(10, 2)])).Error.Code);
        await AssertReservedAsync(0);
    }

    [Fact]
    public async Task A_failed_release_throws_so_the_inbox_can_retry_the_whole_order()
    {
        await StockAsync(10, 3);
        await StockAsync(20, 3);
        Assert.True((await ReserveAsync(1, [new(10, 2), new(20, 2)])).IsSuccess);
        await using var context = NewContext();
        await context.Database.ExecuteSqlAsync(
            $"UPDATE inventory_items SET reserved_quantity = 1 WHERE product_variant_id = 20", Ct);

        var exception = await Assert.ThrowsAsync<Exception>(() =>
            DispatchAsync("ordering.order-cancelled", Cancellation(1, 10, 1)));

        Assert.Contains("inventory_item.insufficient_reserved_stock", exception.Message);
        await AssertReservedAsync(2, 1);
        Assert.Equal(StockReservationStatus.Active, (await context.StockReservations.SingleAsync(Ct)).Status);
    }

    [Fact]
    public async Task Cancellation_uses_the_reservation_even_when_the_event_lists_another_variant()
    {
        await StockAsync(10, 5);
        await StockAsync(20, 5);
        Assert.True((await ReserveAsync(1, [new(10, 2)])).IsSuccess);
        Assert.True((await ReserveAsync(2, [new(20, 3)])).IsSuccess);

        await DispatchAsync("ordering.order-cancelled", Cancellation(1, 20, 1));
        await DispatchAsync("ordering.order-cancelled", Cancellation(1, 20, 1));

        await AssertReservedAsync(0, 3);
        await using var context = NewContext();
        var cancelled = await context.StockReservations.SingleAsync(r => r.OrderId == 1, Ct);
        Assert.Equal(StockReservationStatus.Released, cancelled.Status);
    }

    [Fact]
    public async Task Cancellation_without_a_reservation_closes_only_the_cancelled_order()
    {
        await StockAsync(10, 5);
        Assert.True((await ReserveAsync(2, [new(10, 3)])).IsSuccess);
        var cancelled = Cancellation(1, 10, 2);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await DispatchAsync("ordering.order-cancelled", cancelled);

            await using var context = NewContext();
            var released = await context.StockReservations.Include(r => r.Items).SingleAsync(r => r.OrderId == 1, Ct);
            Assert.Equal(StockReservationStatus.Released, released.Status);
            Assert.Empty(released.Items);
            var other = await context.StockReservations.SingleAsync(r => r.OrderId == 2, Ct);
            Assert.Equal(StockReservationStatus.Active, other.Status);

            Assert.Equal("stock_reservation.closed", (await ReserveAsync(1, [new(10, 2)])).Error.Code);
            await AssertReservedAsync(3);
        }
    }

    private static object Cancellation(long orderId, long variantId, int quantity) => new
    {
        Id = Guid.NewGuid(), OccurredAt = DateTimeOffset.UnixEpoch, OrderId = orderId, UserId = Guid.NewGuid(),
        Reason = "Đổi ý", CancelledBy = "Customer",
        CancelledOrderItems = new[] { new { ProductVariantId = variantId, Quantity = quantity } }
    };

    private async Task DispatchAsync(string name, object payload, bool rollback = false)
    {
        await using var scope = _services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IIntegrationEventDispatcher>();
        await using var transaction = await context.Database.BeginTransactionAsync(Ct);

        await dispatcher.DispatchAsync(name, JsonSerializer.Serialize(payload), Ct);

        Assert.Same(transaction, context.Database.CurrentTransaction);
        if (rollback)
            await transaction.RollbackAsync(Ct);
        else
            await transaction.CommitAsync(Ct);
    }

    private ApplicationDbContext NewContext() => new(_options);

    private async Task StockAsync(long variantId, int quantity)
    {
        await using var context = NewContext();
        var item = await context.InventoryItems.SingleOrDefaultAsync(i => i.ProductVariantId == variantId, Ct);
        if (item is null)
        {
            item = InventoryItem.Create(1, variantId, $"SKU-{variantId}", DateTimeOffset.UnixEpoch).Value;
            context.Add(item);
            await context.SaveChangesAsync(Ct);
        }

        var adjustment = new AdjustInventoryItem.Command(item.Id, quantity, "Delivery", Guid.NewGuid());
        Assert.True((await SendAsync(adjustment)).IsSuccess);
    }

    private async Task AssertReservedAsync(params int[] expected)
    {
        await using var context = NewContext();
        var quantities = await context.InventoryItems.OrderBy(i => i.ProductVariantId)
            .Select(i => i.ReservedQuantity).ToArrayAsync(Ct);
        Assert.Equal(expected, quantities);
    }

    private Task<Result> ReserveAsync(long orderId, IReadOnlyList<CreateReservation.ItemDto> items) =>
        SendAsync(new CreateReservation.Command(orderId, items));

    private Task<Result> ReleaseAsync(long orderId) => SendAsync(new ReleaseReservation.Command(orderId));

    private async Task<Result> SendAsync(ICommand command)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, Ct);
    }

    private static async Task<Result[]> TogetherAsync(int count, Func<int, Task<Result>> action)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(1, count).Select(async id =>
        {
            await start.Task;
            return await action(id);
        }).ToArray();

        start.SetResult();
        return await Task.WhenAll(tasks);
    }
}
