using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Vendora.BuildingBlocks.Messaging.EfCore.Outbox;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Services.Ordering.Infrastructure.Persistence;
using static Vendora.IntegrationTests.Ordering.OrderingApi;

namespace Vendora.IntegrationTests.Ordering;

public sealed class CancelOrderApiTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string CancelUrl = "/api/orders/cancel";
    private const string PrepareUrl = "/api/orders/prepare";
    private static readonly Guid Staff = Guid.NewGuid();

    private readonly OrderingApi _api = new();
    private string _database = null!;
    private long _orderId;

    public async ValueTask InitializeAsync()
    {
        _database = await postgres.CreateDatabaseAsync(Ct);
        await _api.StartAsync(_database);
        _api.Add(variantId: 7, quantity: 3, price: 100);
        _api.Add(variantId: 8, quantity: 1, price: 200);
        _orderId = (await ReadAsync(await _api.PlaceAsync([7, 8], 30_500), HttpStatusCode.Created)).GetProperty("orderId").GetInt64();
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Cancelling_saves_the_status_the_history_and_the_event_together()
    {
        Assert.Equal(HttpStatusCode.OK, (await CancelAsync(reason: " Đổi ý ")).StatusCode);

        await using var db = NewContext();
        var order = await db.Orders.Include(o => o.StatusHistory).SingleAsync(Ct);
        Assert.Equal((OrderStatus.Cancelled, "Đổi ý"), (order.Status, order.CancelReason));
        var line = order.StatusHistory.MaxBy(l => l.Id)!;
        Assert.Equal((OrderStatus.Confirmed, OrderStatus.Cancelled, Customer, "Đổi ý"), (line.FromStatus, line.ToStatus, line.ActorId, line.Note));

        var payload = await ReadCancelledEventAsync(db);
        Assert.Equal(_orderId, payload.GetProperty("OrderId").GetInt64());
        Assert.Equal(Customer, payload.GetProperty("UserId").GetGuid());
        Assert.Equal("Đổi ý", payload.GetProperty("Reason").GetString());
        Assert.Equal("Customer", payload.GetProperty("CancelledBy").GetString());
        Assert.Equal([(7L, 3), (8L, 1)], payload.GetProperty("CancelledOrderItems").EnumerateArray()
            .Select(i => (i.GetProperty("ProductVariantId").GetInt64(), i.GetProperty("Quantity").GetInt32())).Order());

        await AssertRefusedAsync(await CancelAsync(), HttpStatusCode.Conflict, "order.cannot_cancel");
        await ReadCancelledEventAsync(db);
    }

    [Fact]
    public async Task Reason_is_optional()
    {
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsync(CancelUrl, new { orderId = _orderId })).StatusCode);

        await using var db = NewContext();
        Assert.Null((await db.Orders.SingleAsync(Ct)).CancelReason);
        Assert.Equal(JsonValueKind.Null, (await ReadCancelledEventAsync(db)).GetProperty("Reason").ValueKind);
    }

    [Fact]
    public async Task Refused_cancellation_changes_nothing()
    {
        await AssertRefusedAsync(
            await CancelAsync(reason: new string('a', Order.MaxCancelReasonLength + 1)),
            HttpStatusCode.BadRequest, "order.cancel_reason_too_long");
        await AssertRefusedAsync(
            await CancelAsync(customer: Guid.NewGuid()), HttpStatusCode.NotFound, "cancelling_order.order_not_found");
        await AssertRefusedAsync(
            await _api.PostAsync(CancelUrl, new { orderId = _orderId + 1 }),
            HttpStatusCode.NotFound, "cancelling_order.order_not_found");
        await AssertStatusAsync(OrderStatus.Confirmed);

        Assert.True((await PrepareAsync()).IsSuccessStatusCode);
        await AssertRefusedAsync(await CancelAsync(), HttpStatusCode.Conflict, "order.cannot_cancel");
        await AssertStatusAsync(OrderStatus.Preparing);
    }

    [Fact]
    public async Task Order_waiting_for_payment_can_be_cancelled()
    {
        await using var db = NewContext();
        // No request leads to this status until online payment exists.
        await db.Orders.ExecuteUpdateAsync(set => set.SetProperty(o => o.Status, OrderStatus.AwaitingPayment), Ct);

        Assert.Equal(HttpStatusCode.OK, (await CancelAsync()).StatusCode);

        Assert.Equal(OrderStatus.Cancelled, (await db.Orders.SingleAsync(Ct)).Status);
        await ReadCancelledEventAsync(db);
    }

    [Fact]
    public async Task Customer_and_staff_changing_the_order_at_once_leave_one_winner()
    {
        // Both requests read the confirmed order, then wait for this row lock before they save. Either may go first.
        await using var connection = new NpgsqlConnection(_database);
        var blocker = await LockOrderAsync(connection, "SELECT 1 FROM orders FOR NO KEY UPDATE");
        var cancelling = CancelAsync();
        var preparing = PrepareAsync();
        await WaitForBlockedRequestsAsync(2);
        await blocker.CommitAsync(Ct);

        var (cancelled, prepared) = (await cancelling, await preparing);

        Assert.NotEqual(cancelled.IsSuccessStatusCode, prepared.IsSuccessStatusCode);
        await AssertRefusedAsync(
            cancelled.IsSuccessStatusCode ? prepared : cancelled, HttpStatusCode.Conflict, "order.concurrency_conflict");
        await AssertStatusAsync(cancelled.IsSuccessStatusCode ? OrderStatus.Cancelled : OrderStatus.Preparing);
    }

    [Fact]
    public async Task Order_that_changes_while_it_is_being_cancelled_is_not_cancelled()
    {
        await using var connection = new NpgsqlConnection(_database);
        var staff = await LockOrderAsync(connection, "UPDATE orders SET status = 'Preparing'");
        var cancelling = CancelAsync();
        await WaitForBlockedRequestsAsync(1);
        await staff.CommitAsync(Ct);

        await AssertRefusedAsync(await cancelling, HttpStatusCode.Conflict, "order.concurrency_conflict");

        await using var db = NewContext();
        var order = await db.Orders.Include(o => o.StatusHistory).SingleAsync(Ct);
        Assert.Equal((OrderStatus.Preparing, null, 2), (order.Status, order.CancelReason, order.StatusHistory.Count));
    }

    private Task<HttpResponseMessage> CancelAsync(string? reason = null, Guid? customer = null) =>
        _api.PostAsync(CancelUrl, new { orderId = _orderId, reason }, customer: customer);

    private Task<HttpResponseMessage> PrepareAsync() =>
        _api.PostAsync(PrepareUrl, new { orderId = _orderId }, customer: Staff, role: "Employee");

    private async Task AssertRefusedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(code, (await ReadAsync(response, status)).GetProperty("code").GetString());

        await using var db = NewContext();
        var cancelledOrders = await db.Orders.CountAsync(o => o.Status == OrderStatus.Cancelled, Ct);
        Assert.Equal(cancelledOrders, await CancelledEvents(db).CountAsync(Ct));
    }

    private async Task AssertStatusAsync(OrderStatus expected)
    {
        await using var db = NewContext();
        var order = await db.Orders.Include(o => o.StatusHistory).SingleAsync(Ct);
        Assert.Equal(expected, order.Status);
        Assert.Equal(expected, order.StatusHistory.MaxBy(line => line.Id)!.ToStatus);
        Assert.Equal(expected is OrderStatus.Confirmed ? 2 : 3, order.StatusHistory.Count);
    }

    private static async Task<JsonElement> ReadCancelledEventAsync(ApplicationDbContext db) =>
        JsonSerializer.Deserialize<JsonElement>((await CancelledEvents(db).AsNoTracking().SingleAsync(Ct)).Payload);

    private static IQueryable<OutboxMessage> CancelledEvents(ApplicationDbContext db) =>
        db.Set<OutboxMessage>().Where(message => message.Type == "ordering.order-cancelled");

    // The transaction holds the lock until it is committed.
    private static async Task<NpgsqlTransaction> LockOrderAsync(NpgsqlConnection connection, string sql)
    {
        await connection.OpenAsync(Ct);
        var transaction = await connection.BeginTransactionAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(Ct);
        return transaction;
    }

    private async Task WaitForBlockedRequestsAsync(int count)
    {
        await using var connection = new NpgsqlConnection(_database);
        await connection.OpenAsync(Ct);
        await using var blocked = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", connection);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while ((long)(await blocked.ExecuteScalarAsync(timeout.Token))! < count)
            await Task.Delay(20, timeout.Token);
    }

    private ApplicationDbContext NewContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(_database).Options);
}
