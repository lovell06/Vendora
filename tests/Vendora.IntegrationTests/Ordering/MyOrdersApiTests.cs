using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Services.Ordering.Infrastructure.Persistence;
using static Vendora.IntegrationTests.Ordering.OrderingApi;

namespace Vendora.IntegrationTests.Ordering;

public sealed class MyOrdersApiTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string ListUrl = "/api/orders/list";
    private static readonly Guid Staff = Guid.NewGuid();
    private static readonly DateTimeOffset Noon = new(2026, 12, 1, 5, 0, 0, TimeSpan.Zero);

    private readonly OrderingApi _api = new();
    private DbContextOptions<ApplicationDbContext> _options = null!;

    public async ValueTask InitializeAsync()
    {
        var database = await postgres.CreateDatabaseAsync(Ct);
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(database).Options;
        await _api.StartAsync(database);
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Pages_hold_every_order_once_from_the_newest_even_when_orders_share_a_time()
    {
        // Five orders at each of five times, saved out of time order.
        var orders = Enumerable.Range(0, 25).Select(i => NewOrder(Customer, Noon.AddMinutes(i * 7 % 5))).ToList();
        await SaveAsync([.. orders, NewOrder(Guid.NewGuid(), Noon)]);

        List<long> ids = [];
        foreach (var (page, count) in new[] { (1, 10), (2, 10), (3, 5), (4, 0) })
        {
            var body = await ListAsync($"page={page}&size=10");
            Assert.Equal((page, 10, 25), (Int(body, "page"), Int(body, "size"), Int(body, "totalCount")));
            Assert.Equal(count, body.GetProperty("items").GetArrayLength());
            ids.AddRange(Ids(body));
        }

        Assert.Equal(orders.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Select(o => o.Id), ids);
        Assert.Equal(ids, Ids(await ListAsync("page=1&size=100")));
    }

    [Fact]
    public async Task List_describes_each_order_by_its_first_item()
    {
        var order = NewOrder(Customer, Noon, Item(7, "Phone", "Black"), Item(8, "Case", "Red"), Item(9, "Cable", "1 m"));
        await SaveAsync(order);

        var item = Assert.Single((await ListAsync("page=1&size=10")).GetProperty("items").EnumerateArray());

        Assert.Equal((order.Id, "Pending", "VND"), (item.GetProperty("id").GetInt64(), Text(item, "status"), Text(item, "currency")));
        Assert.Equal((330m, Noon, 3), (item.GetProperty("total").GetDecimal(), item.GetProperty("createdAt").GetDateTimeOffset(), Int(item, "itemCount")));
        var first = item.GetProperty("firstItem");
        Assert.Equal((70, 7, "Phone", "Black"), (Int(first, "productId"), Int(first, "productVariantId"), Text(first, "productName"), Text(first, "variantName")));
    }

    [Theory]
    [InlineData("", 9)]
    [InlineData("&status=", 9)]
    [InlineData("&status=Confirmed", 1)]
    [InlineData("&status=awaitingpayment&status=CONFIRMED&status=Preparing&status=Preparing", 3)]
    public async Task List_can_be_limited_to_some_statuses(string filter, int expected)
    {
        await SaveOneInEveryStatusAsync();

        var body = await ListAsync($"page=1&size=2{filter}");

        Assert.Equal(expected, Int(body, "totalCount"));
        Assert.Equal(Math.Min(expected, 2), body.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("page=0&size=10", "listing_orders.invalid_page_number")]
    [InlineData("page=2147483647&size=2", "listing_orders.invalid_page_number")]
    [InlineData("page=1&size=0", "listing_orders.invalid_page_size")]
    [InlineData("page=1&size=101", "listing_orders.invalid_page_size")]
    [InlineData("page=1&size=10&status=Confirmed&status=Lost", "listing_orders.invalid_status")]
    [InlineData("page=1&size=10&status=3", "listing_orders.invalid_status")]
    public async Task List_refuses_a_page_or_status_that_does_not_exist(string query, string code)
    {
        var problem = await ReadAsync(await _api.GetAsync($"{ListUrl}?{query}"), HttpStatusCode.BadRequest);

        Assert.Equal(code, Text(problem, "code"));
    }

    [Fact]
    public async Task Detail_has_everything_about_the_order_but_not_who_handled_it()
    {
        _api.Add(variantId: 7, quantity: 3, price: 100);
        _api.Add(variantId: 8, quantity: 1, price: 200);
        var id = (await ReadAsync(await _api.PlaceAsync([7, 8], 30_500, note: "Gọi trước 10 phút"), HttpStatusCode.Created))
            .GetProperty("orderId").GetInt64();
        _api.Clock.Advance(TimeSpan.FromHours(1));
        await _api.PostAsync("/api/orders/prepare", new { orderId = id }, customer: Staff, role: "Employee");

        var response = await _api.GetAsync($"/api/orders/{id}");
        var order = (await ReadAsync(response, HttpStatusCode.OK)).GetProperty("order");

        Assert.Equal((id, "Preparing", false), (order.GetProperty("id").GetInt64(), Text(order, "status"), order.GetProperty("canCancel").GetBoolean()));
        Assert.Equal((500m, 30_000m, 30_500m, "VND"),
            (order.GetProperty("subtotal").GetDecimal(), order.GetProperty("shippingFee").GetDecimal(), order.GetProperty("total").GetDecimal(), Text(order, "currency")));
        Assert.Equal(("Cod", "Unpaid"), (Text(order, "paymentMethod"), Text(order, "paymentStatus")));
        Assert.All(["paymentExpiresAt", "paidAt", "carrier", "trackingCode", "cancelReason"],
            name => Assert.Equal(JsonValueKind.Null, order.GetProperty(name).ValueKind));

        Assert.Equal(
            """{"recipientName":"Lan","phoneNumber":"0901234567","province":"Đà Nẵng","district":"Hải Châu","ward":"Hải Châu 1","street":"2 Bạch Đằng","note":"Gọi trước 10 phút"}""",
            Compact(order.GetProperty("shippingAddress")));
        Assert.Equal(
            """
            [{"productId":10,"productVariantId":7,"sku":"SKU-7","productName":"Phone","variantName":"Black","unitPrice":100,"quantity":3,"lineTotal":300},{"productId":10,"productVariantId":8,"sku":"SKU-8","productName":"Phone","variantName":"Black","unitPrice":200,"quantity":1,"lineTotal":200}]
            """,
            Compact(order.GetProperty("items")));

        var history = order.GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(["Pending", "Confirmed", "Preparing"], history.Select(line => Text(line, "status")));
        Assert.Equal(TimeSpan.FromHours(1), history[2].GetProperty("occurredAt").GetDateTimeOffset() - history[1].GetProperty("occurredAt").GetDateTimeOffset());
        Assert.DoesNotContain(Staff.ToString(), await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Can_cancel_says_what_cancelling_would_do()
    {
        await SaveOneInEveryStatusAsync();

        foreach (var id in Ids(await ListAsync("page=1&size=100")))
        {
            var canCancel = (await DetailAsync(id)).GetProperty("canCancel").GetBoolean();
            var cancelled = await _api.PostAsync("/api/orders/cancel", new { orderId = id, reason = "Đổi ý" });

            Assert.Equal(canCancel ? HttpStatusCode.OK : HttpStatusCode.Conflict, cancelled.StatusCode);
            if (!canCancel)
                continue;

            var after = await DetailAsync(id);
            Assert.Equal(("Cancelled", "Đổi ý", false), (Text(after, "status"), Text(after, "cancelReason"), after.GetProperty("canCancel").GetBoolean()));
            Assert.Equal("Đổi ý", Text(after.GetProperty("history").EnumerateArray().Last(), "note"));
        }
    }

    [Fact]
    public async Task Order_from_before_addresses_were_saved_can_still_be_read()
    {
        var order = NewOrder(Customer, Noon);
        await SaveAsync(order);
        await using (var db = new ApplicationDbContext(_options))
            await db.Database.ExecuteSqlRawAsync(
                """
                UPDATE orders SET customer_email = NULL, shipping_recipient_name = NULL, shipping_phone_number = NULL,
                    shipping_province = NULL, shipping_district = NULL, shipping_ward = NULL, shipping_street = NULL, shipping_note = NULL;
                DELETE FROM order_status_history;
                """, Ct);

        var detail = await DetailAsync(order.Id);

        Assert.Equal(JsonValueKind.Null, detail.GetProperty("shippingAddress").ValueKind);
        Assert.Equal(0, detail.GetProperty("history").GetArrayLength());
    }

    [Fact]
    public async Task Customers_only_see_their_own_orders()
    {
        var order = NewOrder(Customer, Noon);
        await SaveAsync(order);

        foreach (var response in new[]
        {
            await _api.GetAsync($"/api/orders/{order.Id}", customer: Guid.NewGuid()),
            await _api.GetAsync($"/api/orders/{order.Id}", customer: Staff, role: "Employee"),
            await _api.GetAsync($"/api/orders/{order.Id + 1}")
        })
            Assert.Equal("getting_order.not_found", Text(await ReadAsync(response, HttpStatusCode.NotFound), "code"));

        var others = await ReadAsync(await _api.GetAsync($"{ListUrl}?page=1&size=10", customer: Guid.NewGuid()), HttpStatusCode.OK);
        Assert.Equal((0, 0), (Int(others, "totalCount"), others.GetProperty("items").GetArrayLength()));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.GetAsync($"{ListUrl}?page=1&size=10", role: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.GetAsync($"/api/orders/{order.Id}", role: null)).StatusCode);
    }

    private async Task<JsonElement> ListAsync(string query) =>
        await ReadAsync(await _api.GetAsync($"{ListUrl}?{query}"), HttpStatusCode.OK);

    private async Task<JsonElement> DetailAsync(long id) =>
        (await ReadAsync(await _api.GetAsync($"/api/orders/{id}"), HttpStatusCode.OK)).GetProperty("order");

    private async Task SaveAsync(params Order[] orders)
    {
        await using var db = new ApplicationDbContext(_options);
        // One at a time, so that the IDs follow the order of the list.
        foreach (var order in orders)
        {
            db.Add(order);
            await db.SaveChangesAsync(Ct);
        }
    }

    // Some statuses cannot be reached through the API yet.
    private async Task SaveOneInEveryStatusAsync()
    {
        foreach (var status in Enum.GetValues<OrderStatus>())
        {
            var order = NewOrder(Customer, Noon);
            await SaveAsync(order);
            await using var db = new ApplicationDbContext(_options);
            await db.Orders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(set => set.SetProperty(o => o.Status, status), Ct);
        }
    }

    private static Order NewOrder(Guid customer, DateTimeOffset createdAt, params OrderItem[] items) => Order.Place(
        customer, Email,
        ShippingAddress.Create("Lan", "0901234567", "Đà Nẵng", null, "Hải Châu", "2 Bạch Đằng", null).Value,
        PaymentMethod.Cod, Guid.NewGuid().ToString("N"),
        OrderPricing.Calculate(items is [] ? [Item(7, "Phone", "Black")] : items, new ShippingFeePolicy(30, 500_000)).Value,
        createdAt);

    private static OrderItem Item(long variantId, string productName, string variantName) =>
        OrderItem.Create(variantId * 10, variantId, $"SKU-{variantId}", productName, variantName, quantity: 1, unitPrice: 100).Value;

    private static IEnumerable<long> Ids(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetInt64());

    private static int Int(JsonElement json, string name) => json.GetProperty(name).GetInt32();

    private static string? Text(JsonElement json, string name) => json.GetProperty(name).GetString();

    private static readonly JsonSerializerOptions Unescaped = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Compact(JsonElement json) => JsonSerializer.Serialize(json, Unescaped);
}
