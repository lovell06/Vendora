using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Catalog.Application.Abstractions.Storage;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Domain.Categories;
using Vendora.Services.Catalog.Infrastructure.Persistence;
using Vendora.Services.Catalog.Infrastructure.Repositories;

namespace Vendora.IntegrationTests.Catalog;

public sealed class CreateProductTests(PostgresServer postgres)
{
    [Fact]
    public async Task Sku_of_another_product_is_refused_and_leaves_nothing_behind()
    {
        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await postgres.CreateDatabaseAsync(ct))
            .Options;

        await using var setup = new ApplicationDbContext(options);
        await setup.Database.MigrateAsync(ct);
        var category = Category.Create("Phones", DateTimeOffset.UtcNow).Value;
        setup.Add(category);
        await setup.SaveChangesAsync(ct);

        var storage = new InMemoryStorage();
        await CreateAsync(options, storage, "First", category.Id, ct);
        var imagesOfFirst = storage.Keys.ToArray();

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => CreateAsync(options, storage, "Second", category.Id, ct));

        // The API turns this violation into 409 catalog.duplicate.
        var violation = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, violation.SqlState);
        Assert.Equal(["First"], await setup.Products.Select(product => product.Name).ToListAsync(ct));
        Assert.Equal(imagesOfFirst, storage.Keys);
    }

    private static async Task CreateAsync(
        DbContextOptions<ApplicationDbContext> options,
        IObjectStorage storage,
        string name,
        int categoryId,
        CancellationToken ct)
    {
        await using var context = new ApplicationDbContext(options);
        var handler = new CreateProduct.Handler(
            new EfCoreProductRepository(context),
            new EfCoreCategoryRepository(context),
            new IgnoredOutbox(),
            storage,
            new EfCoreUnitOfWork(context),
            NullLogger<CreateProduct.Handler>.Instance,
            TimeProvider.System);

        var result = await handler.Handle(
            new CreateProduct.Command(
                name,
                Description: null,
                Brand: "Acme",
                categoryId,
                Currency: "VND",
                IsVisible: true,
                [new CreateProduct.ProductVariantDto { Sku = "SKU-1", Name = "Black", Price = 100, ImageIndexes = [0] }],
                [new CreateProduct.ProductImageUploadDto(() => new MemoryStream([1]), "image/png", 1, IsPrimary: true)]),
            ct);

        Assert.True(result.IsSuccess);
    }

    private sealed class IgnoredOutbox : IIntegrationEventOutbox
    {
        public void Add<TEvent>(TEvent @event, DateTimeOffset createdAt) where TEvent : IIntegrationEvent
        {
        }
    }

    private sealed class InMemoryStorage : IObjectStorage
    {
        public List<string> Keys { get; } = [];

        public Task<string> StoreAsync(Stream content, string contentType, string prefix, CancellationToken ct = default)
        {
            var key = $"{prefix}/{Guid.NewGuid()}";
            Keys.Add(key);
            return Task.FromResult(key);
        }

        public Task<Stream?> ReadAsStreamAsync(string objectKey, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task DeleteIfExistsAsync(string objectKey, CancellationToken ct = default)
        {
            Keys.Remove(objectKey);
            return Task.CompletedTask;
        }
    }
}
