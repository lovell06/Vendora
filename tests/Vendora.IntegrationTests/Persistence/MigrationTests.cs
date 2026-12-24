using Microsoft.EntityFrameworkCore;
using Vendora.IntegrationTests.Infrastructure;
using CartDbContext = Vendora.Services.Cart.Infrastructure.Persistence.ApplicationDbContext;
using CatalogDbContext = Vendora.Services.Catalog.Infrastructure.Persistence.ApplicationDbContext;
using IdentityDbContext = Vendora.Services.Identity.Infrastructure.Persistence.ApplicationDbContext;
using InventoryDbContext = Vendora.Services.Inventory.Infrastructure.Persistence.ApplicationDbContext;
using OrderingDbContext = Vendora.Services.Ordering.Infrastructure.Persistence.ApplicationDbContext;

namespace Vendora.IntegrationTests.Persistence;

public sealed class MigrationTests(PostgresServer postgres)
{
    [Fact]
    public Task Cart() => VerifyAsync<CartDbContext>(options => new CartDbContext(options));

    [Fact]
    public Task Catalog() => VerifyAsync<CatalogDbContext>(options => new CatalogDbContext(options));

    [Fact]
    public Task Identity() => VerifyAsync<IdentityDbContext>(options => new IdentityDbContext(options));

    [Fact]
    public Task Inventory() => VerifyAsync<InventoryDbContext>(options => new InventoryDbContext(options));

    [Fact]
    public Task Ordering() => VerifyAsync<OrderingDbContext>(options => new OrderingDbContext(options));

    // Migrations must build the schema from an empty database, and the model must not be ahead of them.
    private async Task VerifyAsync<TDbContext>(Func<DbContextOptions<TDbContext>, TDbContext> create)
        where TDbContext : DbContext
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await postgres.CreateDatabaseAsync(ct);
        var options = new DbContextOptionsBuilder<TDbContext>().UseNpgsql(connectionString).Options;

        await using var context = create(options);
        await context.Database.MigrateAsync(ct);

        Assert.Empty(await context.Database.GetPendingMigrationsAsync(ct));
        Assert.False(context.Database.HasPendingModelChanges());
    }
}
