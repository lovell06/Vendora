using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Services.Ordering.Infrastructure.Clients;
using Vendora.TestSupport;

namespace Vendora.UnitTests.Ordering;

public sealed class HttpInventoryServiceClientTests
{
    private const string Insufficient = "inventory_item.insufficient_available_stock";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reservation_sends_only_the_order_id_variants_and_quantities_without_a_token()
    {
        var client = CreateClient(async (request, ct) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("http://inventory/internal/reservations", request.RequestUri!.AbsoluteUri);
            Assert.Null(request.Headers.Authorization);
            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
            Assert.Equal(42, body.GetProperty("orderId").GetInt64());
            var items = body.GetProperty("items").EnumerateArray();
            Assert.Equal([(7L, 3), (8L, 1)], items.Select(item =>
                (item.GetProperty("productVariantId").GetInt64(), item.GetProperty("quantity").GetInt32())));
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var items = new[]
        {
            OrderItem.Create(1, 7, "SKU-7", "Phone", "Black", 3, 100).Value,
            OrderItem.Create(1, 8, "SKU-8", "Phone", "White", 1, 150).Value
        };

        Assert.True((await client.ReserveAsync(42, items, Ct)).IsSuccess);
    }

    [Fact]
    public async Task Only_insufficient_stock_is_a_validation_error()
    {
        var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = JsonContent.Create(new { code = Insufficient, detail = "Stock is too low." })
        }));

        var error = (await client.ReserveAsync(42, [], Ct)).Error;

        Assert.Equal((ErrorType.Validation, Insufficient, "Stock is too low."), (error.Type, error.Code, error.Message));
    }

    [Theory]
    [InlineData(400, "stock_reservation.items_empty")]
    [InlineData(401, "unauthorized")]
    [InlineData(409, "stock_reservation.closed")]
    [InlineData(422, Insufficient)]
    [InlineData(500, Insufficient)]
    [InlineData(503, "unavailable")]
    public async Task Other_errors_are_unavailable(int status, string code)
    {
        var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = JsonContent.Create(new { code })
        }));

        AssertUnavailable((await client.ReserveAsync(42, [], Ct)).Error);
    }

    [Fact]
    public async Task A_lost_connection_is_unavailable()
    {
        var client = CreateClient((_, _) => throw new HttpRequestException("Connection lost."));

        AssertUnavailable((await client.ReserveAsync(42, [], Ct)).Error);
    }

    [Fact]
    public async Task A_timeout_is_unavailable()
    {
        var client = CreateClient(WaitAsync, TimeSpan.FromMilliseconds(50));

        AssertUnavailable((await client.ReserveAsync(42, [], Ct)).Error);
    }

    [Fact]
    public async Task Caller_cancellation_is_not_a_timeout()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var client = CreateClient((request, token) =>
        {
            source.Cancel();
            return WaitAsync(request, token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ReserveAsync(42, [], source.Token));
    }

    private static async Task<HttpResponseMessage> WaitAsync(HttpRequestMessage request, CancellationToken ct)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }

    private static HttpInventoryServiceClient CreateClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond, TimeSpan? timeout = null) =>
        new(new HttpClient(new FakeHttpMessageHandler(respond))
        {
            BaseAddress = new Uri("http://inventory"),
            Timeout = timeout ?? TimeSpan.FromSeconds(5)
        });

    private static void AssertUnavailable(Error error)
    {
        Assert.Equal((ErrorType.Unavailable, "placing_order.service_unavailable"), (error.Type, error.Code));
        Assert.Contains("Inventory", error.Message);
    }
}
