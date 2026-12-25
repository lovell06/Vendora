using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Vendora.BuildingBlocks.Results;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Inventory.Application.Abstractions.Persistence.Exceptions;
using Vendora.Services.Inventory.Application.InventoryItems;
using Vendora.Services.Inventory.Domain.InventoryItems;
using Vendora.Services.Inventory.Infrastructure.Persistence;
using Vendora.Services.Inventory.Infrastructure.Queries;
using Vendora.Services.Inventory.Infrastructure.Repositories;

namespace Vendora.IntegrationTests.Inventory;

public sealed class InventoryManagementTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly Guid AdminId = Guid.NewGuid();

    private DbContextOptions<ApplicationDbContext> _options = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await postgres.CreateDatabaseAsync(Ct))
            .Options;

        await using var context = NewContext();
        await context.Database.MigrateAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task History_is_newest_first_and_adds_up_to_the_stock()
    {
        var item = await AddItemAsync(variantId: 1, "SHOE-41");
        var other = await AddItemAsync(variantId: 2, "SHOE-42");
        await AdjustAsync(item, 10, " Delivery ");
        await AdjustAsync(other, 99);
        await AdjustAsync(item, -3, "Damaged");
        Assert.True((await AdjustAsync(item, -8)).IsFailure);
        await AdjustAsync(item, 5, "Delivery");

        await using var context = NewContext();
        var queries = new EfCoreListInventoryAdjustmentsQueryService(context);
        var first = await queries.ExecuteAsync(new(ProductVariantId: 1, Page: 1, Size: 2), Ct);
        var second = await queries.ExecuteAsync(new(ProductVariantId: 1, Page: 2, Size: 2), Ct);

        Assert.Equal(3, first!.TotalCount);
        Assert.Equal([(5, "Delivery"), (-3, "Damaged")], first.Adjustments.Select(a => (a.QuantityChange, a.Reason)));
        var oldest = Assert.Single(second!.Adjustments);
        Assert.Equal((10, "Manual", "Delivery", AdminId, null),
            (oldest.QuantityChange, oldest.Type, oldest.Reason, oldest.CreatedBy, oldest.OrderId));

        var stock = await context.InventoryItems.Include(i => i.Adjustments).SingleAsync(i => i.Id == item, Ct);
        Assert.Equal(12, stock.OnHandQuantity);
        Assert.Equal(stock.OnHandQuantity, stock.Adjustments.Sum(a => a.QuantityChange));
    }

    [Fact]
    public async Task History_of_a_variant_without_stock_record_is_null_and_of_a_new_one_is_empty()
    {
        await AddItemAsync(variantId: 1, "NEW");

        await using var context = NewContext();
        var queries = new EfCoreListInventoryAdjustmentsQueryService(context);

        Assert.Empty((await queries.ExecuteAsync(new(1, 1, 20), Ct))!.Adjustments);
        Assert.Null(await queries.ExecuteAsync(new(99, 1, 20), Ct));
    }

    [Fact]
    public async Task Second_person_to_save_the_same_item_gets_a_conflict()
    {
        var item = await AddItemAsync(variantId: 1, "SKU");
        await using var slow = NewContext();
        // Loaded before the other person saves. The handler below gets this same instance.
        await slow.InventoryItems.SingleAsync(i => i.Id == item, Ct);

        Assert.True((await AdjustAsync(item, 10)).IsSuccess);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => AdjustAsync(item, 7, context: slow));

        await using var context = NewContext();
        var stock = await context.InventoryItems.Include(i => i.Adjustments).SingleAsync(Ct);
        Assert.Equal((10, 1), (stock.OnHandQuantity, stock.Adjustments.Count));
    }

    [Fact]
    public async Task List_finds_items_by_sku_and_by_what_is_left_to_sell()
    {
        await AdjustAsync(await AddItemAsync(variantId: 1, "SHOE-41"), 10);
        await AdjustAsync(await AddItemAsync(variantId: 2, "SHOE-42"), 10);
        await AddItemAsync(variantId: 3, "HAT_1");
        await using var context = NewContext();
        (await context.InventoryItems.SingleAsync(i => i.ProductVariantId == 2, Ct)).Reserve(8, DateTimeOffset.UtcNow);
        await context.SaveChangesAsync(Ct);

        await AssertSkusAsync(new(1, 20), "HAT_1", "SHOE-41", "SHOE-42");
        await AssertSkusAsync(new(1, 20, Sku: " shoe "), "SHOE-41", "SHOE-42");
        // An underscore is an ordinary character here, not "any character".
        await AssertSkusAsync(new(1, 20, Sku: "_"), "HAT_1");
        await AssertSkusAsync(new(1, 20, MaxAvailable: 2), "HAT_1", "SHOE-42");
        await AssertSkusAsync(new(1, 20, MaxAvailable: 1), "HAT_1");
        await AssertSkusAsync(new(1, 20, Sku: "SHOE", MaxAvailable: 2), "SHOE-42");

        var quantities = await new EfCoreListAvailabilityQueryService(context).ExecuteAsync([1, 2, 3, 99], Ct);
        Assert.Equal([(1, 10), (2, 2), (3, 0)], quantities.OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value)));

        async Task AssertSkusAsync(ListInventoryItems.Query query, params string[] skus)
        {
            var response = await new EfCoreListInventoryItemsQueryService(context).ExecuteAsync(query, Ct);

            Assert.Equal(skus, response.InventoryItems.Select(i => i.Sku).Order(StringComparer.Ordinal));
            Assert.Equal(skus.Length, response.TotalCount);
            Assert.All(response.InventoryItems, i => Assert.Equal(i.OnHandQuantity - i.ReservedQuantity, i.AvailableQuantity));
        }
    }

    [Fact]
    public async Task An_order_changes_an_item_once_per_type()
    {
        var item = await AddItemAsync(variantId: 1, "SKU");

        await InsertAsync("Shipment", orderId: 5);
        await InsertAsync("Return", orderId: 5);
        await InsertAsync("Shipment", orderId: 6);
        // Without an order, the same item can have any number of lines.
        await InsertAsync("Manual", orderId: null);
        await InsertAsync("Manual", orderId: null);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync("Shipment", orderId: 5));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);

        async Task InsertAsync(string type, long? orderId)
        {
            await using var context = NewContext();
            await context.Database.ExecuteSqlAsync(
                $"""
                 INSERT INTO inventory_adjustments (id, inventory_item_id, quantity_change, reason, type, order_id, created_at)
                 VALUES ({Guid.NewGuid()}, {item}, 1, 'Test', {type}, {orderId}, now())
                 """, Ct);
        }
    }

    private ApplicationDbContext NewContext() => new(_options);

    private async Task<long> AddItemAsync(long variantId, string sku)
    {
        await using var context = NewContext();
        var item = InventoryItem.Create(productId: 1, variantId, sku, DateTimeOffset.UtcNow).Value;
        context.Add(item);
        await context.SaveChangesAsync(Ct);
        return item.Id;
    }

    private async Task<Result> AdjustAsync(
        long itemId, int quantityChange, string reason = "Count", ApplicationDbContext? context = null)
    {
        await using var ownContext = context is null ? NewContext() : null;
        context ??= ownContext!;

        return await new AdjustInventoryItem.Handler(
                new EfCoreInventoryItemRepository(context),
                new EfCoreUnitOfWork(context),
                NullLogger<AdjustInventoryItem.Handler>.Instance,
                TimeProvider.System)
            .Handle(new(itemId, quantityChange, reason, AdminId), Ct);
    }
}
