using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Vendora.BuildingBlocks.Http;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Inventory.Api;
using Vendora.Services.Inventory.Api.Extensions;
using Vendora.Services.Inventory.Application;
using Vendora.Services.Inventory.Application.StockReservations;
using Vendora.Services.Inventory.Domain.InventoryItems;
using Vendora.Services.Inventory.Infrastructure;
using Vendora.Services.Inventory.Infrastructure.Persistence;

namespace Vendora.IntegrationTests.Inventory;

public sealed class ReservationApiTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Url = "/internal/reservations";
    private readonly RSA _key = RSA.Create(2048);
    private readonly string _publicKeyPath = Path.GetTempFileName();
    private WebApplication _app = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await File.WriteAllTextAsync(_publicKeyPath, _key.ExportSubjectPublicKeyInfoPem(), Ct);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var database = new NpgsqlConnectionStringBuilder(await postgres.CreateDatabaseAsync(Ct)) { Pooling = false };
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = database.ConnectionString,
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:PublicKeyPath"] = _publicKeyPath
        });

        builder.Services
            .AddApplicationLayer()
            .AddInfrastructureLayer(builder.Configuration)
            .AddApiLayer(builder.Configuration);

        _app = builder.Build();
        _app.UseVendoraProblemDetails();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapEndpoints();

        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync(Ct);

        var now = DateTimeOffset.UnixEpoch;
        var item = InventoryItem.Create(1, 10, "SKU-10", now).Value;
        context.Add(item);
        await context.SaveChangesAsync(Ct);
        var adjustment = InventoryAdjustment.Create(item.Id, 5, "Delivery", Guid.NewGuid(), now).Value;
        Assert.True(item.AdjustStock(adjustment, now).IsSuccess);
        await context.SaveChangesAsync(Ct);

        await _app.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _key.Dispose();
        File.Delete(_publicKeyPath);
    }

    [Fact]
    public async Task A_signed_in_customer_cannot_reserve_stock_through_the_removed_endpoint()
    {
        using var client = _app.GetTestClient();
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            Claims = new Dictionary<string, object> { ["sub"] = Guid.NewGuid().ToString(), ["role"] = "Customer" },
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(_key), SecurityAlgorithms.RsaSha256)
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var request = new { items = new[] { new { productVariantId = 10, quantity = 2 } } };

        using var response = await client.PostAsJsonAsync("/api/inventory-items/reserve", request, Ct);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(0, await context.InventoryItems.Select(i => i.ReservedQuantity).SingleAsync(Ct));
    }

    [Fact]
    public async Task Anonymous_requests_reserve_once_and_conflict_on_changes_or_a_closed_order()
    {
        using var client = _app.GetTestClient();
        var request = new { orderId = 1, items = new[] { new { productVariantId = 10, quantity = 2 } } };

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var response = await client.PostAsJsonAsync(Url, request, Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Empty(await response.Content.ReadAsByteArrayAsync(Ct));
        }

        await AssertProblemAsync(client, new { orderId = 1, items = new[] { new { productVariantId = 10, quantity = 3 } } },
            HttpStatusCode.Conflict, "stock_reservation.items_differ");
        await AssertProblemAsync(client, new { orderId = 1, items = new[] { new { productVariantId = 99, quantity = 2 } } },
            HttpStatusCode.Conflict, "stock_reservation.items_differ");

        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(2, await context.InventoryItems.Select(i => i.ReservedQuantity).SingleAsync(Ct));
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        Assert.True((await sender.Send(new ReleaseReservation.Command(1), Ct)).IsSuccess);

        await AssertProblemAsync(client, request, HttpStatusCode.Conflict, "stock_reservation.closed");
        Assert.Equal(0, await context.InventoryItems.Select(i => i.ReservedQuantity).SingleAsync(Ct));
    }

    [Theory]
    [InlineData(0, 10, 1, "stock_reservation.order_id_invalid")]
    [InlineData(-1, 10, 1, "stock_reservation.order_id_invalid")]
    [InlineData(1, 10, 0, "inventory_item.invalid_quantity")]
    [InlineData(1, 10, -1, "inventory_item.invalid_quantity")]
    [InlineData(1, 10, 6, "inventory_item.insufficient_available_stock")]
    [InlineData(1, 99, 1, "inventory_item.insufficient_available_stock")]
    public async Task Invalid_or_unavailable_items_leave_no_reservation(
        long orderId, long productVariantId, int quantity, string code)
    {
        using var client = _app.GetTestClient();
        var request = new { orderId, items = new[] { new { productVariantId, quantity } } };

        await AssertProblemAsync(client, request, HttpStatusCode.BadRequest, code);

        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await context.StockReservations.AnyAsync(Ct));
        Assert.Equal(0, (await context.InventoryItems.SingleAsync(Ct)).ReservedQuantity);
    }

    [Fact]
    public async Task An_empty_or_missing_list_returns_the_same_error()
    {
        using var client = _app.GetTestClient();
        await AssertProblemAsync(client, new { orderId = 1, items = Array.Empty<object>() },
            HttpStatusCode.BadRequest, "stock_reservation.items_empty");
        await AssertProblemAsync(client, new { orderId = 1 }, HttpStatusCode.BadRequest, "stock_reservation.items_empty");
    }

    private static async Task AssertProblemAsync(HttpClient client, object body, HttpStatusCode status, string code)
    {
        using var response = await client.PostAsJsonAsync(Url, body, Ct);

        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }
}
