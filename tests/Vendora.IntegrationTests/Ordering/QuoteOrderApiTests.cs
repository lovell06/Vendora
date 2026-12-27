using System.Net;
using Microsoft.Extensions.Options;
using static Vendora.IntegrationTests.Ordering.OrderingApi;

namespace Vendora.IntegrationTests.Ordering;

// A quote saves nothing, so this runs the API without a database.
public sealed class QuoteOrderApiTests : IAsyncLifetime
{
    private const string Url = "/api/orders/quote";
    private readonly OrderingApi _api = new();

    public ValueTask InitializeAsync() => _api.StartAsync();
    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Theory]
    [InlineData(499_999, 30_000)]
    [InlineData(500_000, 0)]
    [InlineData(500_001, 0)]
    public async Task Quote_adds_the_shipping_fee_below_the_threshold(decimal subtotal, decimal expectedFee)
    {
        _api.Add(variantId: 1, quantity: 2, price: 100_000);
        _api.Add(variantId: 2, quantity: 1, price: subtotal - 200_000);

        // Repeating an item must not count it twice.
        var quote = await ReadAsync(await PostAsync(Url, [1, 2, 1]), HttpStatusCode.OK);

        Assert.Equal(subtotal, quote.GetProperty("subtotal").GetDecimal());
        Assert.Equal(expectedFee, quote.GetProperty("shippingFee").GetDecimal());
        Assert.Equal(500_000, quote.GetProperty("freeShippingThreshold").GetDecimal());
        Assert.Equal(subtotal + expectedFee, quote.GetProperty("total").GetDecimal());
        Assert.Equal("VND", quote.GetProperty("currency").GetString());

        var first = quote.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("productVariantId").GetInt64() == 1);
        Assert.Equal(2, quote.GetProperty("items").GetArrayLength());
        Assert.Equal(
            (2, 100_000m, 200_000m),
            (first.GetProperty("quantity").GetInt32(), first.GetProperty("unitPrice").GetDecimal(), first.GetProperty("lineTotal").GetDecimal()));
    }

    [Fact]
    public async Task Items_no_longer_for_sale_are_named()
    {
        _api.Add(variantId: 1, quantity: 1, price: 100);
        _api.Add(variantId: 2, quantity: 1, price: 100, isPurchasable: false);
        _api.Add(variantId: 3, quantity: 1, price: 100, currency: "USD", isPurchasable: false);

        var problem = await ReadAsync(await PostAsync(Url, [1, 2, 3]), HttpStatusCode.Conflict);

        Assert.Equal("placing_order.item_unavailable", problem.GetProperty("code").GetString());
        Assert.Equal(
            ["2", "3"],
            problem.GetProperty("errors").GetProperty("productVariantIds").EnumerateArray().Select(id => id.GetString()).Order());
    }

    [Theory]
    [InlineData("VND")]
    [InlineData("USD")]
    public async Task Items_must_all_be_priced_in_vnd(string otherCurrency)
    {
        _api.Add(variantId: 1, quantity: 1, price: 100, currency: "USD");
        _api.Add(variantId: 2, quantity: 1, price: 100, currency: otherCurrency);

        var problem = await ReadAsync(await PostAsync(Url, [1, 2]), HttpStatusCode.BadRequest);

        Assert.Equal("placing_order.currency_type_count", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Item_that_is_not_in_the_cart_is_not_found()
    {
        _api.Add(variantId: 1, quantity: 1, price: 100);

        var problem = await ReadAsync(await PostAsync(Url, [1, 2]), HttpStatusCode.NotFound);

        Assert.Equal("getting_selected_item.product_not_found_in_cart", problem.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(Url)]
    [InlineData("/api/orders/place")]
    public async Task Only_customers_may_quote_or_place(string url)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(url, [1], role: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(url, [1], role: "Admin")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(url, [1], role: "Employee")).StatusCode);
    }

    [Theory]
    [InlineData(null, "500000")]
    [InlineData("30000", "-1")]
    public async Task Api_does_not_start_without_valid_shipping_fees(string? flatFee, string? freeThreshold)
    {
        await using var app = _api.CreateApp(flatFee, freeThreshold);

        await Assert.ThrowsAsync<OptionsValidationException>(() => app.StartAsync(Ct));
    }

    [Theory]
    [InlineData("cart")]
    [InlineData("catalog")]
    public async Task Quote_returns_unavailable_when_a_service_does_not_answer(string service)
    {
        _api.Add(1, 1, 100);
        _api.Responders[service] = async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        };

        var problem = await ReadAsync(await PostAsync(Url, [1]), HttpStatusCode.ServiceUnavailable);

        Assert.Equal("placing_order.service_unavailable", problem.GetProperty("code").GetString());
    }

    private Task<HttpResponseMessage> PostAsync(string url, long[] productVariantIds, string? role = "Customer") =>
        url == PlaceUrl
            ? _api.PlaceAsync(productVariantIds, expectedTotal: 100, role: role)
            : _api.PostAsync(url, new { productVariantIds }, role: role);
}
