using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Vendora.BuildingBlocks.Messaging.EfCore.Outbox;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Ordering.Application.IntegrationEvents;
using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Services.Ordering.Infrastructure.Persistence;
using static Vendora.IntegrationTests.Ordering.OrderingApi;

namespace Vendora.IntegrationTests.Ordering;

public sealed class PlaceOrderApiTests(PostgresServer postgres) : IAsyncLifetime
{
    private const decimal Total = 270_000;
    private const string Insufficient = "inventory_item.insufficient_available_stock";
    private const string Unavailable = "placing_order.service_unavailable";
    private readonly OrderingApi _api = new();
    private DbContextOptions<ApplicationDbContext> _options = null!;
    private Func<CancellationToken, Task<HttpResponseMessage>> _reserve = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

    public async ValueTask InitializeAsync()
    {
        var database = new NpgsqlConnectionStringBuilder(await postgres.CreateDatabaseAsync(Ct)) { Pooling = false };
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(database.ConnectionString).Options;
        await _api.StartAsync(database.ConnectionString);
        _api.Add(7, 2, 100_000);
        _api.Add(8, 1, 40_000);
        _api.Responders["inventory"] = AnswerAsInventoryAsync;
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Theory]
    [InlineData("Giao buổi sáng", "Giao buổi sáng")]
    [InlineData("  ", "Gọi trước")]
    [InlineData(null, "Gọi trước")]
    public async Task Cod_saves_the_address_price_history_and_both_events(string? note, string expectedNote)
    {
        var createdAt = _api.Clock.GetUtcNow();
        var key = new string('a', 64);
        using var response = await _api.PlaceAsync([7, 8, 7], Total, key, paymentMethod: "cOd", note: note);
        var body = await ReadAsync(response, HttpStatusCode.Created);

        await using var db = new ApplicationDbContext(_options);
        var order = await db.Orders.Include(o => o.StatusHistory).Include(o => o.Items).SingleAsync(Ct);
        Assert.Equal($"/api/orders/{order.Id}", response.Headers.Location!.OriginalString);
        AssertOrder(body, order.Id, "Confirmed");
        Assert.Equal(["identity", "cart", "catalog", "inventory"], _api.Calls);
        Assert.Equal((Customer, Email, key), (order.UserId, order.CustomerEmail, order.IdempotencyKey));
        Assert.Equal(ShippingAddress.Create("Lan", "0901234567", "Đà Nẵng", "Hải Châu", "Hải Châu 1", "2 Bạch Đằng", expectedNote).Value,
            order.ShippingAddress);
        Assert.Equal((PaymentMethod.Cod, PaymentStatus.Unpaid), (order.PaymentMethod, order.PaymentStatus));
        Assert.Equal((240_000m, 30_000m, Total, "VND"), (order.Subtotal, order.ShippingFee, order.Total, order.Currency));
        Assert.Equal([(7L, 2, 100_000m), (8L, 1, 40_000m)], order.Items.OrderBy(i => i.VariantId)
            .Select(i => (i.VariantId, i.Quantity, i.UnitPrice)));
        Assert.Equal(createdAt, order.CreatedAt);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        AssertHistory(order, OrderStatus.Confirmed, reason: null);
        await AssertConfirmedEventsAsync(db, order.Id);
    }

    [Fact]
    public async Task Ten_simultaneous_requests_insert_once_and_reserve_once()
    {
        // Hold all ten requests past the initial lookup to exercise the unique index.
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var count = 0;
        var answer = _api.Responders["catalog"];
        _api.Responders["catalog"] = async (request, ct) =>
        {
            if (Interlocked.Increment(ref count) == 10)
                ready.SetResult();
            await ready.Task.WaitAsync(ct);
            return await answer(request, ct);
        };

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => _api.PlaceAsync([7, 8], Total)));

        await using var db = new ApplicationDbContext(_options);
        var order = await db.Orders.SingleAsync(Ct);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(10, count);
        Assert.Single(_api.Calls, service => service == "inventory");
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(9, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        foreach (var response in responses)
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(order.Id, body.GetProperty("orderId").GetInt64());
        }
        await AssertConfirmedEventsAsync(db, order.Id);
    }

    [Fact]
    public async Task A_replay_after_cart_cleanup_skips_even_payment_and_address_validation()
    {
        var original = await ReadAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.Created);
        _api.Cart.Clear();
        _api.Calls.Clear();

        var replay = await ReadAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.OK);
        var changed = await ReadAsync(await _api.PlaceAsync([], 0, paymentMethod: 0), HttpStatusCode.OK);

        var orderId = original.GetProperty("orderId").GetInt64();
        AssertOrder(replay, orderId, "Confirmed");
        AssertOrder(changed, orderId, "Confirmed");
        Assert.Empty(_api.Calls);
        await using var db = new ApplicationDbContext(_options);
        Assert.Equal(1, await db.Orders.CountAsync(Ct));
    }

    [Fact]
    public async Task Two_customers_can_use_the_same_key()
    {
        var other = Guid.NewGuid();
        var first = await ReadAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.Created);
        var second = await ReadAsync(await _api.PlaceAsync([7, 8], Total, customer: other), HttpStatusCode.Created);

        Assert.NotEqual(first.GetProperty("orderId").GetInt64(), second.GetProperty("orderId").GetInt64());
        await using var db = new ApplicationDbContext(_options);
        Assert.Equal([Customer, other], await db.Orders.OrderBy(o => o.Id).Select(o => o.UserId).ToListAsync(Ct));
        Assert.Equal(2, _api.Calls.Count(service => service == "inventory"));
    }

    [Fact]
    public async Task A_rejected_order_is_replayed_and_only_a_new_key_tries_again()
    {
        _reserve = _ => Task.FromResult(Json(HttpStatusCode.BadRequest, new { code = Insufficient }));
        await AssertRejectedAsync(HttpStatusCode.BadRequest, Insufficient);
        _api.Calls.Clear();
        _reserve = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

        var replay = await ReadAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.OK);
        Assert.Empty(_api.Calls);
        await using var db = new ApplicationDbContext(_options);
        var original = await db.Orders.SingleAsync(Ct);
        AssertOrder(replay, original.Id, "Rejected");

        var retry = await ReadAsync(await _api.PlaceAsync([7, 8], Total, key: "key-2"), HttpStatusCode.Created);
        var next = await db.Orders.SingleAsync(o => o.IdempotencyKey == "key-2", Ct);
        AssertOrder(retry, next.Id, "Confirmed");
        Assert.NotEqual(original.Id, next.Id);
        Assert.Equal(2, await db.Orders.CountAsync(Ct));
        Assert.Single(_api.Calls, service => service == "inventory");
    }

    [Fact]
    public async Task Invalid_keys_are_rejected_before_everything_else()
    {
        foreach (var key in new[] { null, "", "  ", new string('k', 65), "legacy-", "legacy-123" })
        {
            var response = await _api.PlaceAsync([7, 8], Total, key, paymentMethod: "Vnpay");
            await AssertNotSavedAsync(response, HttpStatusCode.BadRequest, "placing_order.idempotency_key_required");
        }
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public async Task Only_the_name_Cod_is_accepted()
    {
        foreach (var method in new object[] { "Vnpay", "unknown", "0", 0, 1, "" })
        {
            var response = await _api.PlaceAsync([7, 8], Total, paymentMethod: method);
            await AssertNotSavedAsync(response, HttpStatusCode.BadRequest, "placing_order.payment_method_not_supported");
        }
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public async Task Missing_and_invalid_addresses_are_rejected_before_pricing()
    {
        _api.Responders["identity"] = (_, _) => Task.FromResult(Json(HttpStatusCode.NotFound, new { code = "address.not_found" }));
        await AssertNotSavedAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.NotFound,
            "placing_order.shipping_address_not_found");

        _api.Responders["identity"] = (_, _) => Task.FromResult(Json(HttpStatusCode.OK, new
        {
            recipientName = "Lan", phoneNumber = " ", province = "Đà Nẵng", ward = "Hải Châu 1", street = "2 Bạch Đằng"
        }));
        await AssertNotSavedAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.BadRequest, "order.shipping_address_invalid");
        Assert.Equal(["identity", "identity"], _api.Calls);
    }

    [Fact]
    public async Task An_invalid_note_is_rejected_before_pricing()
    {
        var response = await _api.PlaceAsync([7, 8], Total, note: new string('a', ShippingAddress.MaxNoteLength + 1));
        await AssertNotSavedAsync(response, HttpStatusCode.BadRequest, "order.shipping_address_invalid");
        Assert.Equal(["identity"], _api.Calls);
    }

    [Fact]
    public async Task Pricing_failures_keep_their_codes_and_name_every_unavailable_item()
    {
        await AssertNotSavedAsync(await _api.PlaceAsync([7, 99], 0), HttpStatusCode.NotFound,
            "getting_selected_item.product_not_found_in_cart");
        _api.Add(8, 1, 40_000, currency: "USD");
        await AssertNotSavedAsync(await _api.PlaceAsync([7, 8], 0), HttpStatusCode.BadRequest,
            "placing_order.currency_type_count");

        _api.Add(1, 1, 100);
        _api.Add(2, 1, 100, isPurchasable: false);
        _api.Add(3, 1, 100, currency: "USD", isPurchasable: false);
        var problem = await AssertNotSavedAsync(await _api.PlaceAsync([1, 2, 3], 0), HttpStatusCode.Conflict,
            "placing_order.item_unavailable");
        Assert.Equal(["2", "3"], problem.GetProperty("errors").GetProperty("productVariantIds")
            .EnumerateArray().Select(id => id.GetString()).Order());
    }

    [Fact]
    public async Task A_total_that_excludes_shipping_is_stale()
    {
        await AssertNotSavedAsync(await _api.PlaceAsync([7, 8], 240_000), HttpStatusCode.Conflict, "placing_order.price_changed");
        Assert.Equal(["identity", "cart", "catalog"], _api.Calls);
    }

    [Theory]
    [InlineData("identity")]
    [InlineData("cart")]
    [InlineData("catalog")]
    public async Task An_unavailable_service_before_reservation_leaves_no_order(string service)
    {
        _api.Responders[service] = (_, _) => throw new HttpRequestException("Disconnected");
        await AssertNotSavedAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.ServiceUnavailable, Unavailable);
        _api.Responders[service] = (_, _) => throw new TaskCanceledException("Timed out");
        await AssertNotSavedAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.ServiceUnavailable, Unavailable);
        _api.Responders[service] = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
        await AssertNotSavedAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.ServiceUnavailable, Unavailable);
    }

    [Theory]
    [InlineData("timeout")]
    [InlineData("connection")]
    [InlineData("500")]
    [InlineData("closed")]
    public async Task Inventory_failures_reject_the_committed_order_and_request_release_once(string failure)
    {
        var elapsed = new Stopwatch();
        _reserve = async ct =>
        {
            elapsed.Start();
            if (failure == "timeout")
                await Task.Delay(Timeout.Infinite, ct);
            if (failure == "connection")
                throw new HttpRequestException("Disconnected");

            return failure == "closed"
                ? Json(HttpStatusCode.Conflict, new { code = "stock_reservation.closed" })
                : new HttpResponseMessage(HttpStatusCode.InternalServerError);
        };

        await AssertRejectedAsync(HttpStatusCode.ServiceUnavailable, Unavailable);
        if (failure == "timeout")
            Assert.InRange(elapsed.Elapsed.TotalSeconds, 4, 10);
    }

    [Fact]
    public async Task Disconnecting_while_inventory_is_working_still_confirms_and_enqueues_events()
    {
        using var disconnect = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _reserve = async ct =>
        {
            var request = _api.Services.GetRequiredService<IHttpContextAccessor>().HttpContext!;
            var aborted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = request.RequestAborted.Register(() => aborted.SetResult());
            waiting.SetResult();
            await aborted.Task.WaitAsync(ct);
            ct.ThrowIfCancellationRequested();
            return new HttpResponseMessage(HttpStatusCode.OK);
        };

        var pending = _api.PlaceAsync([7, 8], Total, ct: disconnect.Token);
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        await disconnect.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);

        await using var db = new ApplicationDbContext(_options);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (await db.Orders.AnyAsync(o => o.Status == OrderStatus.Pending, timeout.Token))
            await Task.Delay(50, timeout.Token);

        var order = await db.Orders.SingleAsync(Ct);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        await AssertConfirmedEventsAsync(db, order.Id);
    }

    [Fact]
    public async Task A_concurrent_change_wins_and_rolls_back_the_second_history_line_and_events()
    {
        _reserve = async ct =>
        {
            await using var other = new ApplicationDbContext(_options);
            var order = await other.Orders.SingleAsync(ct);
            Assert.True(order.Reject("other", _api.Clock.GetUtcNow()).IsSuccess);
            await other.SaveChangesAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        };

        var problem = await ReadAsync(await _api.PlaceAsync([7, 8], Total), HttpStatusCode.Conflict);

        Assert.Equal("order.concurrency_conflict", problem.GetProperty("code").GetString());
        await using var db = new ApplicationDbContext(_options);
        var saved = await db.Orders.Include(o => o.StatusHistory).SingleAsync(Ct);
        Assert.Equal(OrderStatus.Rejected, saved.Status);
        AssertHistory(saved, OrderStatus.Rejected, "other");
        Assert.False(await db.Set<OutboxMessage>().AnyAsync(Ct));
    }

    private async Task<HttpResponseMessage> AnswerAsInventoryAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/internal/reservations", request.RequestUri!.AbsolutePath);
        Assert.Null(request.Headers.Authorization);
        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
        var id = body.GetProperty("orderId").GetInt64();
        Assert.Equal([(7L, 2), (8L, 1)], body.GetProperty("items").EnumerateArray()
            .Select(item => (item.GetProperty("productVariantId").GetInt64(), item.GetProperty("quantity").GetInt32())).Order());

        // A separate connection cannot see an uncommitted order.
        await using (var db = new ApplicationDbContext(_options))
        {
            var pending = await db.Orders.Include(o => o.StatusHistory).SingleAsync(o => o.Id == id, ct);
            Assert.Equal(OrderStatus.Pending, pending.Status);
            Assert.Equal(OrderStatus.Pending, Assert.Single(pending.StatusHistory).ToStatus);
        }

        _api.Clock.Advance(TimeSpan.FromSeconds(1));
        return await _reserve(ct);
    }

    private static void AssertOrder(JsonElement body, long id, string status)
    {
        Assert.Equal(["orderId", "paymentMethod", "status", "total"], body.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(id, body.GetProperty("orderId").GetInt64());
        Assert.Equal(status, body.GetProperty("status").GetString());
        Assert.Equal(Total, body.GetProperty("total").GetDecimal());
        Assert.Equal("Cod", body.GetProperty("paymentMethod").GetString());
    }

    private static void AssertHistory(Order order, OrderStatus status, string? reason)
    {
        var history = order.StatusHistory.OrderBy(line => line.Id).ToList();
        Assert.Equal(2, history.Count);
        Assert.Equal((null, OrderStatus.Pending, Customer, order.CreatedAt),
            (history[0].FromStatus, history[0].ToStatus, history[0].ActorId, history[0].OccurredAt));
        Assert.Equal((OrderStatus.Pending, status, null, order.CreatedAt.AddSeconds(1), reason),
            (history[1].FromStatus, history[1].ToStatus, history[1].ActorId, history[1].OccurredAt, history[1].Note));
        Assert.Equal(history[1].OccurredAt, order.UpdatedAt);
    }

    private async Task AssertConfirmedEventsAsync(ApplicationDbContext db, long orderId)
    {
        var events = await db.Set<OutboxMessage>().ToListAsync(Ct);
        Assert.Equal(["ordering.order-confirmed", "ordering.order-placed"], events.Select(e => e.Type).Order());
        var placed = JsonSerializer.Deserialize<OrderPlacedEvent>(events.Single(e => e.Type == "ordering.order-placed").Payload)!;
        var confirmed = JsonSerializer.Deserialize<OrderConfirmedEvent>(events.Single(e => e.Type == "ordering.order-confirmed").Payload)!;
        Assert.Equal((Customer, orderId, _api.Clock.GetUtcNow()), (placed.UserId, placed.OrderId, placed.OccurredAt));
        Assert.Equal([7L, 8L], placed.Items.Order());
        Assert.Equal((orderId, _api.Clock.GetUtcNow()), (confirmed.OrderId, confirmed.OccurredAt));
        Assert.NotEqual(placed.Id, confirmed.Id);
    }

    private async Task<JsonElement> AssertNotSavedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var problem = await ReadAsync(response, status);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.DoesNotContain("inventory", _api.Calls);
        await using var db = new ApplicationDbContext(_options);
        Assert.False(await db.Orders.AnyAsync(Ct));
        Assert.False(await db.Set<OutboxMessage>().AnyAsync(Ct));
        return problem;
    }

    private async Task AssertRejectedAsync(HttpStatusCode status, string reason)
    {
        var problem = await ReadAsync(await _api.PlaceAsync([7, 8], Total), status);
        Assert.Equal(reason, problem.GetProperty("code").GetString());
        Assert.Single(_api.Calls, service => service == "inventory");
        await using var db = new ApplicationDbContext(_options);
        var order = await db.Orders.Include(o => o.StatusHistory).SingleAsync(Ct);
        Assert.Equal(OrderStatus.Rejected, order.Status);
        AssertHistory(order, OrderStatus.Rejected, reason);

        var message = await db.Set<OutboxMessage>().SingleAsync(Ct);
        Assert.Equal("ordering.order-rejected", message.Type);
        var rejected = JsonSerializer.Deserialize<OrderRejectedEvent>(message.Payload)!;
        Assert.Equal((order.Id, reason, _api.Clock.GetUtcNow()), (rejected.OrderId, rejected.Reason, rejected.OccurredAt));
    }
}
