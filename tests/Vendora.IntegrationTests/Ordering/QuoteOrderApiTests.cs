using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Vendora.BuildingBlocks.Http;
using Vendora.Services.Ordering.Api;
using Vendora.Services.Ordering.Api.Extensions;
using Vendora.Services.Ordering.Application;
using Vendora.Services.Ordering.Application.Abstractions.Clients;
using Vendora.Services.Ordering.Infrastructure;
using Vendora.Services.Ordering.Infrastructure.Clients;
using Vendora.TestSupport;

namespace Vendora.IntegrationTests.Ordering;

// A quote saves nothing, so this runs the API without a database. Cart and Catalog answer from memory.
public sealed class QuoteOrderApiTests : IAsyncLifetime
{
    private const string Url = "/api/orders/quote";

    private readonly string _publicKeyPath = Path.GetTempFileName();
    private readonly RSA _key = RSA.Create(2048);
    private readonly Dictionary<long, int> _cart = [];
    private readonly Dictionary<long, (decimal Price, string Currency, bool IsPurchasable)> _catalog = [];
    private WebApplication _app = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await File.WriteAllTextAsync(_publicKeyPath, _key.ExportSubjectPublicKeyInfoPem(), Ct);

        _app = CreateApp(flatFee: "30000", freeThreshold: "500000");
        await _app.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _key.Dispose();
        File.Delete(_publicKeyPath);
    }

    [Theory]
    [InlineData(499_999, 30_000)]
    [InlineData(500_000, 0)]
    [InlineData(500_001, 0)]
    public async Task Quote_adds_the_shipping_fee_below_the_threshold(decimal subtotal, decimal expectedFee)
    {
        Add(variantId: 1, quantity: 2, price: 100_000);
        Add(variantId: 2, quantity: 1, price: subtotal - 200_000);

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

    [Theory]
    [InlineData(Url)]
    [InlineData("/api/orders/place")]
    public async Task Items_no_longer_for_sale_are_named(string url)
    {
        Add(variantId: 1, quantity: 1, price: 100);
        Add(variantId: 2, quantity: 1, price: 100, isPurchasable: false);
        Add(variantId: 3, quantity: 1, price: 100, currency: "USD", isPurchasable: false);

        var problem = await ReadAsync(await PostAsync(url, [1, 2, 3]), HttpStatusCode.Conflict);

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
        Add(variantId: 1, quantity: 1, price: 100, currency: "USD");
        Add(variantId: 2, quantity: 1, price: 100, currency: otherCurrency);

        var problem = await ReadAsync(await PostAsync(Url, [1, 2]), HttpStatusCode.BadRequest);

        Assert.Equal("placing_order.currency_type_count", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Item_that_is_not_in_the_cart_is_not_found()
    {
        Add(variantId: 1, quantity: 1, price: 100);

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
        await using var app = CreateApp(flatFee, freeThreshold);

        await Assert.ThrowsAsync<OptionsValidationException>(() => app.StartAsync(Ct));
    }

    private void Add(long variantId, int quantity, decimal price, string currency = "VND", bool isPurchasable = true)
    {
        _cart[variantId] = quantity;
        _catalog[variantId] = (price, currency, isPurchasable);
    }

    private WebApplication CreateApp(string? flatFee, string? freeThreshold)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = "Host=not-used",
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:PublicKeyPath"] = _publicKeyPath,
            ["Services:Cart:BaseAddress"] = "http://cart",
            ["Services:Catalog:BaseAddress"] = "http://catalog",
            ["Services:Inventory:BaseAddress"] = "http://inventory",
            ["Shipping:FlatFee"] = flatFee,
            ["Shipping:FreeThreshold"] = freeThreshold
        });

        builder.Services
            .AddApplicationLayer()
            .AddInfrastructureLayer(builder.Configuration)
            .AddApiLayer(builder.Configuration);

        builder.Services.AddHttpClient<ICartServiceClient, HttpCartServiceClient>()
            .ConfigurePrimaryHttpMessageHandler(() => new FakeHttpMessageHandler(AnswerAsCartAsync));
        builder.Services.AddHttpClient<ICatalogServiceClient, HttpCatalogServiceClient>()
            .ConfigurePrimaryHttpMessageHandler(() => new FakeHttpMessageHandler(AnswerAsCatalogAsync));

        var app = builder.Build();
        app.UseVendoraProblemDetails();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapEndpoints();

        return app;
    }

    // Like Cart: every requested ID, repeated ones included, must match an item.
    private async Task<HttpResponseMessage> AnswerAsCartAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var ids = await ReadIdsAsync(request, ct);
        var items = _cart.Where(item => ids.Contains(item.Key)).ToList();

        return items.Count == ids.Count
            ? Json(HttpStatusCode.OK, new { items = items.Select(i => new { productVariantId = i.Key, quantity = i.Value }) })
            : Json(HttpStatusCode.NotFound, new { status = 404, code = "getting_selected_item.product_not_found_in_cart" });
    }

    private async Task<HttpResponseMessage> AnswerAsCatalogAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var ids = await ReadIdsAsync(request, ct);

        return Json(HttpStatusCode.OK, new
        {
            productVariants = ids.Select(id => new
            {
                productId = 10, variantId = id, productName = "Phone", variantName = "Black", sku = $"SKU-{id}",
                price = _catalog[id].Price, currency = _catalog[id].Currency, isPurchasable = _catalog[id].IsPurchasable
            })
        });
    }

    private static async Task<List<long>> ReadIdsAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
        return [.. body.GetProperty("productVariantIds").EnumerateArray().Select(id => id.GetInt64())];
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body) =>
        new(status) { Content = JsonContent.Create(body) };

    private async Task<HttpResponseMessage> PostAsync(string url, long[] productVariantIds, string? role = "Customer")
    {
        var client = _app.GetTestClient();
        if (role is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(role));

        return await client.PostAsJsonAsync(url, new { productVariantIds }, Ct);
    }

    private string CreateToken(string role) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        Subject = new ClaimsIdentity([new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", role)]),
        Expires = DateTime.UtcNow.AddMinutes(5),
        SigningCredentials = new SigningCredentials(new RsaSecurityKey(_key), SecurityAlgorithms.RsaSha256)
    });

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }
}
