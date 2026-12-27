using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Vendora.BuildingBlocks.Http;
using Vendora.Services.Ordering.Api;
using Vendora.Services.Ordering.Api.Extensions;
using Vendora.Services.Ordering.Application;
using Vendora.Services.Ordering.Application.Abstractions.Clients;
using Vendora.Services.Ordering.Infrastructure;
using Vendora.Services.Ordering.Infrastructure.Clients;
using Vendora.Services.Ordering.Infrastructure.Persistence;
using Vendora.TestSupport;

namespace Vendora.IntegrationTests.Ordering;

internal sealed class OrderingApi : IAsyncDisposable
{
    public const string PlaceUrl = "/api/orders/place";
    public const string Email = "lan@example.test";
    public static readonly Guid Customer = Guid.NewGuid();
    public static readonly Guid AddressId = Guid.NewGuid();
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _publicKeyPath = Path.GetTempFileName();
    private readonly RSA _key = RSA.Create(2048);
    private readonly Dictionary<long, (decimal Price, string Currency, bool IsPurchasable)> _catalog = [];
    private WebApplication _app = null!;

    public IServiceProvider Services => _app.Services;
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
    public Dictionary<long, int> Cart { get; } = [];
    public ConcurrentQueue<string> Calls { get; } = [];
    public Dictionary<string, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> Responders { get; } = [];

    public OrderingApi()
    {
        Responders["cart"] = AnswerAsCartAsync;
        Responders["catalog"] = AnswerAsCatalogAsync;
        Responders["identity"] = (request, _) =>
        {
            Assert.Equal($"/api/users/me/addresses/{AddressId}", request.RequestUri!.AbsolutePath);
            Assert.NotNull(request.Headers.Authorization);
            return Task.FromResult(Json(HttpStatusCode.OK, new
            {
                recipientName = "Lan", phoneNumber = "0901234567", province = "Đà Nẵng",
                district = "Hải Châu", ward = "Hải Châu 1", street = "2 Bạch Đằng", note = "Gọi trước"
            }));
        };
        Responders["inventory"] = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }

    public async ValueTask StartAsync(string? database = null)
    {
        await File.WriteAllTextAsync(_publicKeyPath, _key.ExportSubjectPublicKeyInfoPem(), Ct);
        _app = CreateApp(flatFee: "30000", freeThreshold: "500000", database);
        if (database is not null)
        {
            await using var scope = Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync(Ct);
        }
        await _app.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _key.Dispose();
        File.Delete(_publicKeyPath);
    }

    private FakeHttpMessageHandler CreateHandler() => new((request, ct) =>
    {
        var service = request.RequestUri!.Host;
        Calls.Enqueue(service);
        return Responders[service](request, ct);
    });

    public void Add(long variantId, int quantity, decimal price, string currency = "VND", bool isPurchasable = true)
    {
        Cart[variantId] = quantity;
        _catalog[variantId] = (price, currency, isPurchasable);
    }

    public WebApplication CreateApp(string? flatFee, string? freeThreshold, string? database = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = database ?? "Host=not-used",
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:PublicKeyPath"] = _publicKeyPath,
            ["Services:Identity:BaseAddress"] = "http://identity",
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

        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.Services.AddHttpClient<ICartServiceClient, HttpCartServiceClient>()
            .ConfigurePrimaryHttpMessageHandler(CreateHandler);
        builder.Services.AddHttpClient<ICatalogServiceClient, HttpCatalogServiceClient>()
            .ConfigurePrimaryHttpMessageHandler(CreateHandler);
        builder.Services.AddHttpClient<IIdentityServiceClient, HttpIdentityServiceClient>()
            .ConfigurePrimaryHttpMessageHandler(CreateHandler);
        builder.Services.AddHttpClient<IInventoryServiceClient, HttpInventoryServiceClient>()
            .ConfigurePrimaryHttpMessageHandler(CreateHandler);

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
        var items = Cart.Where(item => ids.Contains(item.Key)).ToList();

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

    public static HttpResponseMessage Json(HttpStatusCode status, object body) =>
        new(status) { Content = JsonContent.Create(body) };

    public Task<HttpResponseMessage> PlaceAsync(
        long[] productVariantIds, decimal expectedTotal, string? key = "key-1", object? paymentMethod = null,
        string? note = null, Guid? customer = null, string? role = "Customer", CancellationToken? ct = null) =>
        PostAsync(PlaceUrl, new
        {
            productVariantIds, shippingAddressId = AddressId, paymentMethod = paymentMethod ?? "Cod", expectedTotal, note
        }, key, customer, role, ct);

    public Task<HttpResponseMessage> PostAsync(
        string url, object body, string? key = null, Guid? customer = null, string? role = "Customer", CancellationToken? ct = null) =>
        SendAsync(HttpMethod.Post, url, JsonContent.Create(body), key, customer, role, ct);

    public Task<HttpResponseMessage> GetAsync(string url, Guid? customer = null, string? role = "Customer") =>
        SendAsync(HttpMethod.Get, url, content: null, key: null, customer, role, ct: null);

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, HttpContent? content, string? key, Guid? customer, string? role, CancellationToken? ct)
    {
        using var client = _app.GetTestClient();
        using var request = new HttpRequestMessage(method, url) { Content = content };
        if (role is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(customer ?? Customer, role));
        if (key is not null)
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);

        return await client.SendAsync(request, ct ?? Ct);
    }

    private string CreateToken(Guid customer, string role) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        Subject = new ClaimsIdentity([new Claim("sub", customer.ToString()), new Claim("role", role), new Claim("email", Email)]),
        Expires = DateTime.UtcNow.AddMinutes(5),
        SigningCredentials = new SigningCredentials(new RsaSecurityKey(_key), SecurityAlgorithms.RsaSha256)
    });

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }
}
