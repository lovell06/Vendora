using System.Net;
using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Vendora.BuildingBlocks.Messaging.EfCore.Outbox;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Ordering.Application.IntegrationEvents;
using Vendora.Services.Ordering.Application.Orders;
using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Services.Ordering.Infrastructure.Persistence;
using Vendora.Services.Ordering.Worker;
using Vendora.Services.Ordering.Worker.OrderExpiry;
using static Vendora.IntegrationTests.Ordering.OrderingApi;

namespace Vendora.IntegrationTests.Ordering;

public sealed class ExpireOrdersTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Broken = "broken@example.test";
    private static readonly TimeSpan PendingAfter = TimeSpan.FromMinutes(2);

    private readonly OrderingApi _api = new();
    private string _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = await postgres.CreateDatabaseAsync(Ct);
        await _api.StartAsync(_database);
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Only_orders_that_are_pending_for_too_long_are_rejected()
    {
        // The clock moves one minute before the first look.
        var expired = await SaveAsync(age: TimeSpan.FromSeconds(61));
        var recent = await SaveAsync(age: TimeSpan.FromSeconds(60));
        var confirmed = await SaveAsync(age: TimeSpan.FromHours(1), OrderStatus.Confirmed);

        using var worker = await StartWorkerAsync();
        Tick();
        await WaitUntilAsync(async () => (await ReadAsync(expired)).Status is OrderStatus.Rejected);

        var order = await ReadAsync(expired);
        var line = order.StatusHistory.MaxBy(l => l.Id)!;
        Assert.Equal((OrderStatus.Pending, OrderStatus.Rejected, null, "placing_order.timed_out", _api.Clock.GetUtcNow()),
            (line.FromStatus, line.ToStatus, line.ActorId, line.Note, line.OccurredAt));
        Assert.Equal((OrderStatus.Pending, OrderStatus.Confirmed), ((await ReadAsync(recent)).Status, (await ReadAsync(confirmed)).Status));

        var rejected = JsonSerializer.Deserialize<OrderRejectedEvent>(Assert.Single(await EventsAsync()).Payload)!;
        Assert.Equal((expired, "placing_order.timed_out", _api.Clock.GetUtcNow()), (rejected.OrderId, rejected.Reason, rejected.OccurredAt));

        // The next look finds the order that was too recent.
        Tick();
        await WaitUntilAsync(async () => (await ReadAsync(recent)).Status is OrderStatus.Rejected);
        Assert.Equal(OrderStatus.Confirmed, (await ReadAsync(confirmed)).Status);
    }

    [Fact]
    public async Task Two_workers_reject_each_order_once()
    {
        await SaveManyAsync(120, Email);

        using var first = await StartWorkerAsync();
        using var second = await StartWorkerAsync();
        Tick();
        await WaitUntilAsync(async () => await CountAsync(OrderStatus.Pending) == 0);
        await Task.WhenAll(first.StopAsync(Ct), second.StopAsync(Ct));

        var events = (await EventsAsync()).Select(e => JsonSerializer.Deserialize<OrderRejectedEvent>(e.Payload)!.OrderId).ToList();
        Assert.Equal(120, events.Count);
        Assert.Distinct(events);
        await using var db = NewContext();
        Assert.True(await db.Orders.AllAsync(o => o.StatusHistory.Count == 2, Ct));
    }

    [Fact]
    public async Task Orders_that_fail_do_not_stop_the_others()
    {
        // More than one batch of them, before the good one.
        await SaveManyAsync(55, Broken);
        var good = await SaveAsync(age: TimeSpan.FromHours(1));
        await using (var db = NewContext())
            await db.Database.ExecuteSqlRawAsync(
                $"""
                 CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'broken order'; END $$;
                 CREATE TRIGGER refuse BEFORE UPDATE ON orders FOR EACH ROW WHEN (OLD.customer_email = '{Broken}') EXECUTE FUNCTION refuse();
                 """, Ct);

        using var worker = await StartWorkerAsync();
        Tick();
        await WaitUntilAsync(async () => (await ReadAsync(good)).Status is OrderStatus.Rejected);

        Assert.Equal(55, await CountAsync(OrderStatus.Pending));
        Assert.Single(await EventsAsync());

        // They are tried again later.
        await using (var db = NewContext())
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER refuse ON orders", Ct);
        Tick();
        await WaitUntilAsync(async () => await CountAsync(OrderStatus.Pending) == 0);
    }

    [Fact]
    public async Task Order_that_changed_or_is_locked_after_it_was_listed_is_left_alone()
    {
        var confirmed = await SaveAsync(age: TimeSpan.FromHours(1), OrderStatus.Confirmed);
        var locked = await SaveAsync(age: TimeSpan.FromHours(1));

        await using var connection = new NpgsqlConnection(_database);
        await connection.OpenAsync(Ct);
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await using (var hold = new NpgsqlCommand($"SELECT 1 FROM orders WHERE id = {locked} FOR UPDATE", connection, transaction))
            await hold.ExecuteNonQueryAsync(Ct);

        // Does not wait for the lock.
        foreach (var id in new[] { confirmed, locked, locked + 1 })
            await ExpireAsync(id).WaitAsync(TimeSpan.FromSeconds(10), Ct);

        Assert.Equal(OrderStatus.Confirmed, (await ReadAsync(confirmed)).Status);
        Assert.Equal(OrderStatus.Pending, (await ReadAsync(locked)).Status);
        Assert.Empty(await EventsAsync());
    }

    [Fact]
    public async Task Placing_that_finishes_after_the_order_was_closed_does_not_confirm_it()
    {
        _api.Add(variantId: 7, quantity: 1, price: 100);
        _api.Responders["inventory"] = async (_, _) =>
        {
            await using var db = NewContext();
            await ExpireAsync(await db.Orders.Select(o => o.Id).SingleAsync(Ct));
            return new HttpResponseMessage(HttpStatusCode.OK);
        };

        var problem = await OrderingApi.ReadAsync(await _api.PlaceAsync([7], 30_100), HttpStatusCode.Conflict);

        Assert.Equal("order.concurrency_conflict", problem.GetProperty("code").GetString());
        Assert.Equal(1, await CountAsync(OrderStatus.Rejected));
        Assert.Equal("ordering.order-rejected", Assert.Single(await EventsAsync()).Type);
    }

    [Theory]
    [InlineData("00:02:00", true)]
    [InlineData("00:00:30", true)]
    [InlineData("00:00:29", false)]
    [InlineData(null, false)]
    public void Worker_does_not_start_when_orders_could_expire_while_they_are_placed(string? pendingAfter, bool starts)
    {
        using var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationManager { ["OrderExpiry:PendingAfter"] = pendingAfter })
            .AddLogging()
            .AddWorkerLayer()
            .BuildServiceProvider();
        var validator = services.GetRequiredService<IStartupValidator>();

        if (starts)
            validator.Validate();
        else
            Assert.Throws<OptionsValidationException>(validator.Validate);
    }

    private async Task<ExpireOrdersService> StartWorkerAsync()
    {
        var worker = new ExpireOrdersService(
            Options.Create(new OrderExpiryOptions { PendingAfter = PendingAfter }),
            _api.Services.GetRequiredService<IServiceScopeFactory>(),
            _api.Clock,
            NullLogger<ExpireOrdersService>.Instance);
        await worker.StartAsync(Ct);
        // The service creates its timer on another thread.
        await Task.Delay(200, Ct);
        return worker;
    }

    private void Tick() => _api.Clock.Advance(TimeSpan.FromMinutes(1));

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        while (!await condition())
            await Task.Delay(50, timeout.Token);
    }

    private async Task ExpireAsync(long id)
    {
        await using var scope = _api.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ExpirePendingOrder.Command(id), Ct);
        Assert.True(result.IsSuccess);
    }

    private async Task<long> SaveAsync(TimeSpan age, OrderStatus status = OrderStatus.Pending)
    {
        await using var db = NewContext();
        var order = NewOrder(Email, age);
        if (status is OrderStatus.Confirmed)
            order.Confirm(order.CreatedAt);
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        return order.Id;
    }

    private async Task SaveManyAsync(int count, string email)
    {
        await using var db = NewContext();
        db.AddRange(Enumerable.Range(0, count).Select(_ => NewOrder(email, TimeSpan.FromHours(1))));
        await db.SaveChangesAsync(Ct);
    }

    private Order NewOrder(string email, TimeSpan age) => Order.Place(
        Customer, email,
        ShippingAddress.Create("Lan", "0901234567", "Đà Nẵng", null, "Hải Châu", "2 Bạch Đằng", null).Value,
        PaymentMethod.Cod, Guid.NewGuid().ToString("N"),
        OrderPricing.Calculate(
            [OrderItem.Create(1, 7, "SKU", "Phone", "Black", 1, 100).Value], new ShippingFeePolicy(30_000, 500_000)).Value,
        _api.Clock.GetUtcNow() - age);

    private async Task<Order> ReadAsync(long id)
    {
        await using var db = NewContext();
        return await db.Orders.Include(o => o.StatusHistory).SingleAsync(o => o.Id == id, Ct);
    }

    private async Task<int> CountAsync(OrderStatus status)
    {
        await using var db = NewContext();
        return await db.Orders.CountAsync(o => o.Status == status, Ct);
    }

    private async Task<List<OutboxMessage>> EventsAsync()
    {
        await using var db = NewContext();
        return await db.Set<OutboxMessage>().ToListAsync(Ct);
    }

    private ApplicationDbContext NewContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(_database).Options);
}
