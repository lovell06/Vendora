using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Services.Ordering.Infrastructure.Persistence;

namespace Vendora.IntegrationTests.Ordering;

public sealed class ExtendOrdersMigrationTests(PostgresServer postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Existing_orders_in_every_status_keep_their_amounts_and_get_the_new_columns()
    {
        await using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await postgres.CreateDatabaseAsync(Ct))
            .Options);
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("Initialize", Ct);

        // Order n has n units of 1000 and one unit of 0.5. The last one is completed, but was never updated.
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO orders (id, user_id, status, created_at, updated_at, currency)
            SELECT n, '00000000-0000-0000-0000-000000000001', status, '2026-12-01', CASE WHEN n < 8 THEN date '2026-12-02' END, 'VND'
            FROM unnest(ARRAY['Pending', 'Rejected', 'Confirmed', 'Preparing', 'Delivering', 'Completed', 'Cancelled', 'Completed'])
                WITH ORDINALITY AS s (status, n);

            INSERT INTO order_items (order_id, product_id, variant_id, sku, product_name, variant_name, quantity, unit_price)
            SELECT id, 1, v, 'SKU', 'Phone', 'Black', CASE v WHEN 1 THEN id ELSE 1 END, CASE v WHEN 1 THEN 1000 ELSE 0.5 END
            FROM orders, generate_series(1, 2) v;
            """, Ct);
        const string totals = "SELECT count(*) || ' orders, ' || sum(quantity * unit_price) AS \"Value\" FROM order_items";
        var before = await context.Database.SqlQueryRaw<string>(totals).SingleAsync(Ct);

        await migrator.MigrateAsync(cancellationToken: Ct);

        Assert.Equal(before, await context.Database.SqlQueryRaw<string>(totals).SingleAsync(Ct));

        var orders = await context.Orders.Include(o => o.Items).Include(o => o.StatusHistory).OrderBy(o => o.Id).ToListAsync(Ct);

        Assert.Equal(
            ["Pending", "Rejected", "Confirmed", "Preparing", "Delivering", "Completed", "Cancelled", "Completed"],
            orders.Select(o => o.Status.ToString()));
        Assert.Distinct(orders.Select(order => order.IdempotencyKey));
        Assert.All(orders, order =>
        {
            Assert.Equal(order.Items.Sum(i => i.SubTotal), order.Total);
            Assert.Equal((order.Id * 1000 + 0.5m, 0m), (order.Subtotal, order.ShippingFee));
            Assert.Equal(($"legacy-{order.Id}", PaymentMethod.Cod), (order.IdempotencyKey, order.PaymentMethod));
            Assert.StartsWith(Order.LegacyIdempotencyKeyPrefix, order.IdempotencyKey);
            Assert.InRange(order.IdempotencyKey.Length, 1, Order.MaxIdempotencyKeyLength);
            Assert.Null(order.CustomerEmail);
            Assert.Null(order.ShippingAddress);
            Assert.Empty(order.StatusHistory);
        });

        Assert.All(orders.Where(o => o.Status is not OrderStatus.Completed),
            order => Assert.Equal((PaymentStatus.Unpaid, null), (order.PaymentStatus, order.PaidAt)));
        Assert.Equal((PaymentStatus.Paid, orders[5].UpdatedAt), (orders[5].PaymentStatus, orders[5].PaidAt));
        Assert.Equal((PaymentStatus.Paid, orders[7].CreatedAt), (orders[7].PaymentStatus, orders[7].PaidAt));

        // An old order carries on like a new one.
        Assert.True(orders[4].Complete(Guid.NewGuid(), DateTimeOffset.UtcNow).IsSuccess);
        await context.SaveChangesAsync(Ct);
        Assert.Equal("Delivering", Assert.Single(orders[4].StatusHistory).FromStatus.ToString());
    }
}
