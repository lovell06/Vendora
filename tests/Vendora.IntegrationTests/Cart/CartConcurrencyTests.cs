using Microsoft.EntityFrameworkCore;
using Vendora.BuildingBlocks.Results;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Cart.Application.Abstractions.Clients;
using Vendora.Services.Cart.Application.Abstractions.Persistence;
using Vendora.Services.Cart.Application.Carts;
using Vendora.Services.Cart.Infrastructure.Persistence;
using Vendora.Services.Cart.Infrastructure.Repositories;
using CartAggregate = Vendora.Services.Cart.Domain.Carts.Cart;

namespace Vendora.IntegrationTests.Cart;

public sealed class CartConcurrencyTests(PostgresServer postgres) : IAsyncLifetime
{
    private const long VariantId = 7;
    private const long OtherVariantId = 8;
    private static readonly Guid UserId = Guid.NewGuid();

    private DbContextOptions<ApplicationDbContext> _options = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await postgres.CreateDatabaseAsync(Ct))
            .Options;

        await using var context = new ApplicationDbContext(_options);
        await context.Database.MigrateAsync(Ct);
        context.Add(CartAggregate.Create(UserId, DateTimeOffset.UtcNow));
        await context.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task No_quantity_is_lost_when_items_are_added_at_the_same_time(bool alreadyInCart)
    {
        var expected = 2 + 3 + 4 + 5;
        if (alreadyInCart)
        {
            await AddAsync(1);
            expected++;
        }

        // Every conflict means that another request was saved, so with four requests three retries are enough.
        var results = await Task.WhenAll(new[] { 2, 3, 4, 5 }.Select(quantity => AddAsync(quantity)));

        Assert.All(results, result => Assert.True(result.IsSuccess));
        Assert.Equal([(VariantId, expected)], await ItemsAsync());
    }

    [Fact]
    public async Task Adding_gives_up_after_three_retries()
    {
        Assert.True((await AddAsync(10, conflicts: 3)).IsSuccess);
        Assert.Equal([(VariantId, 13)], await ItemsAsync());

        var result = await AddAsync(10, conflicts: 4);

        Assert.Equal(("cart.concurrency_conflict", ErrorType.Conflict), (result.Error.Code, result.Error.Type));
        Assert.Equal([(VariantId, 17)], await ItemsAsync());
    }

    [Fact]
    public async Task Removing_an_item_survives_a_change_to_the_cart()
    {
        await AddAsync(1, variantId: OtherVariantId);

        await using var context = new ApplicationDbContext(_options);
        var result = await new RemoveCartItem.Handler(
                new EfCoreCartRepository(context),
                new BusyUnitOfWork(new EfCoreUnitOfWork(context), 1, () => AddAsync(1)),
                TimeProvider.System)
            .Handle(new(UserId, OtherVariantId), Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal([(VariantId, 1)], await ItemsAsync());
    }

    // conflicts: how many times another request adds one piece just before this one is saved.
    private async Task<Result> AddAsync(int quantity, int conflicts = 0, long variantId = VariantId)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new AddCartItem.Handler(
                new EfCoreCartRepository(context),
                new BusyUnitOfWork(new EfCoreUnitOfWork(context), conflicts, () => AddAsync(1)),
                new EverythingOnSale(),
                TimeProvider.System)
            .Handle(new(UserId, variantId, quantity), Ct);
    }

    private async Task<List<(long, int)>> ItemsAsync()
    {
        await using var context = new ApplicationDbContext(_options);
        var items = await context.CartItems.OrderBy(item => item.ProductVariantId).ToListAsync(Ct);
        return [.. items.Select(item => (item.ProductVariantId, item.Quantity))];
    }

    private sealed class BusyUnitOfWork(IUnitOfWork inner, int conflicts, Func<Task> otherRequest) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken ct) => inner.SaveChangesAsync(ct);

        public async Task<bool> TrySaveChangesAsync(CancellationToken ct)
        {
            if (conflicts-- > 0)
                await otherRequest();

            return await inner.TrySaveChangesAsync(ct);
        }
    }

    private sealed class EverythingOnSale : ICatalogServiceClient
    {
        public Task<Result<CatalogVariant>> GetVariantAsync(long productVariantId, CancellationToken ct) =>
            Task.FromResult(Result<CatalogVariant>.Success(new CatalogVariant { IsPurchasable = true }));
    }
}
