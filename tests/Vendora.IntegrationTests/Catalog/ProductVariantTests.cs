using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Results;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Catalog.Application.IntegrationEvents;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Domain.Categories;
using Vendora.Services.Catalog.Domain.Products;
using Vendora.Services.Catalog.Infrastructure.Persistence;
using Vendora.Services.Catalog.Infrastructure.Queries.Products;
using Vendora.Services.Catalog.Infrastructure.Repositories;

namespace Vendora.IntegrationTests.Catalog;

public sealed class ProductVariantTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    private readonly RecordingOutbox _outbox = new();
    private DbContextOptions<ApplicationDbContext> _options = null!;
    private int _categoryId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await postgres.CreateDatabaseAsync(Ct))
            .Options;

        await using var context = new ApplicationDbContext(_options);
        await context.Database.MigrateAsync(Ct);
        var category = Category.Create("Phones", Now).Value;
        context.Add(category);
        await context.SaveChangesAsync(Ct);
        _categoryId = category.Id;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Added_variant_is_saved_with_its_images_and_announced()
    {
        var product = await AddProductAsync("A");

        var result = await AddAsync(new(product.Id, " B ", "White", 200, [product.ImageIds[1], product.ImageIds[0]]));

        var saved = (await LoadAsync(product.Id)).Variants.Single(variant => variant.Id == result.Value.VariantId);
        Assert.Equal(("B", "White", 200m), (saved.Sku, saved.Name, saved.Price));
        Assert.Equal([product.ImageIds[1], product.ImageIds[0]], ImagesOf(saved));

        var added = Assert.IsType<ProductVariantAddedEvent>(Assert.Single(_outbox.Events));
        Assert.Equal((product.Id, saved.Id, "B"), (added.ProductId, added.VariantId, added.Sku));
    }

    [Fact]
    public async Task Sku_that_is_or_was_used_by_the_product_is_refused()
    {
        var product = await AddProductAsync("A", "B");
        Assert.True((await RemoveAsync(product.Id, product.VariantIds[1])).IsSuccess);

        Assert.Equal("product_variant.exists_by_sku", (await AddAsync(new(product.Id, "A", "Name", 1, []))).Error.Code);
        Assert.Equal("product_variant.exists_by_sku", (await AddAsync(new(product.Id, "B", "Name", 1, []))).Error.Code);
        Assert.Empty(_outbox.Events);
    }

    [Fact]
    public async Task Sku_of_another_product_is_refused_by_the_database()
    {
        await AddProductAsync("A");
        var other = await AddProductAsync("B");

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(new(other.Id, "A", "Name", 1, [])));

        // The API turns this violation into 409 catalog.duplicate.
        Assert.Equal(
            PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        Assert.Single((await LoadAsync(other.Id)).Variants);
        Assert.Empty(_outbox.Events);
    }

    [Fact]
    public async Task Name_price_and_images_can_change()
    {
        var product = await AddProductAsync("A");
        var (first, second) = (product.ImageIds[0], product.ImageIds[1]);

        // Reordering, dropping and clearing all have to get past the unique indexes on the images.
        foreach (var images in new long[][] { [first, second], [second, first], [first], [second], [], [first] })
        {
            Assert.True((await UpdateAsync(new(product.Id, product.VariantIds[0], "Blue", 150, images))).IsSuccess);

            var variant = Assert.Single((await LoadAsync(product.Id)).Variants);
            Assert.Equal(("A", "Blue", 150m), (variant.Sku, variant.Name, variant.Price));
            Assert.Equal(images, ImagesOf(variant));
        }
    }

    [Fact]
    public async Task Removed_variant_stays_in_the_database_but_cannot_be_bought()
    {
        var product = await AddProductAsync("A", "B");
        var removedId = product.VariantIds[0];

        Assert.True((await RemoveAsync(product.Id, removedId)).IsSuccess);

        Assert.True((await LoadAsync(product.Id)).Variants.Single(variant => variant.Id == removedId).IsDeleted);
        await using var context = new ApplicationDbContext(_options);
        var variant = await new EfCoreGetVariantQueryService(context).ExecuteAsync(new(removedId), Ct);
        Assert.False(variant!.ProductVariant.IsPurchasable);

        AssertVariantNotFound(await RemoveAsync(product.Id, removedId));
        AssertVariantNotFound(await UpdateAsync(new(product.Id, removedId, "Name", 1, [])));
    }

    [Fact]
    public async Task Last_variant_on_sale_cannot_be_removed()
    {
        var product = await AddProductAsync("A", "B");
        await RemoveAsync(product.Id, product.VariantIds[0]);

        var result = await RemoveAsync(product.Id, product.VariantIds[1]);

        Assert.Equal(("product.last_variant", ErrorType.Conflict), (result.Error.Code, result.Error.Type));
        Assert.Single((await LoadAsync(product.Id)).Variants, variant => !variant.IsDeleted);
    }

    [Fact]
    public async Task Variants_and_images_of_another_product_are_not_found()
    {
        var product = await AddProductAsync("A", "B");
        var other = await AddProductAsync("C", "D");

        AssertVariantNotFound(await UpdateAsync(new(product.Id, other.VariantIds[0], "Name", 1, [])));
        AssertVariantNotFound(await RemoveAsync(product.Id, other.VariantIds[0]));

        long[] foreignImage = [other.ImageIds[0]];
        Assert.Equal(
            "product.not_contains_image", (await AddAsync(new(product.Id, "E", "Name", 1, foreignImage))).Error.Code);
        Assert.Equal(
            "product.not_contains_image",
            (await UpdateAsync(new(product.Id, product.VariantIds[0], "Name", 1, foreignImage))).Error.Code);
    }

    [Fact]
    public async Task Broken_rule_changes_nothing()
    {
        var product = await AddProductAsync("A");
        var (id, variantId, image) = (product.Id, product.VariantIds[0], product.ImageIds[0]);

        Assert.Equal("product_variant.price_must_be_positive", (await AddAsync(new(id, "B", "Name", 0, []))).Error.Code);
        Assert.Equal("product_variant.sku_null_or_empty", (await AddAsync(new(id, " ", "Name", 1, []))).Error.Code);
        Assert.Equal("product_variant.sku_too_long", (await AddAsync(new(id, new('B', 21), "Name", 1, []))).Error.Code);
        Assert.Equal(
            "product_variant.name_too_long", (await UpdateAsync(new(id, variantId, new('N', 257), 1, []))).Error.Code);
        Assert.Equal("product_variant.name_is_null_or_empty", (await UpdateAsync(new(id, variantId, "", 1, []))).Error.Code);
        Assert.Equal(
            "product_variant.price_must_be_positive", (await UpdateAsync(new(id, variantId, "New", 0, []))).Error.Code);
        Assert.Equal(
            "product_variant.image_duplicated", (await UpdateAsync(new(id, variantId, "New", 1, [image, image]))).Error.Code);

        var variant = Assert.Single((await LoadAsync(id)).Variants);
        Assert.Equal(("Black", 100m), (variant.Name, variant.Price));
    }

    [Fact]
    public async Task Missing_or_deleted_product_is_not_found()
    {
        var product = await AddProductAsync("A", "B");
        await using (var context = new ApplicationDbContext(_options))
        {
            (await context.Products.SingleAsync(Ct)).Delete(Now);
            await context.SaveChangesAsync(Ct);
        }

        foreach (var id in new[] { product.Id, product.Id + 1 })
        {
            Assert.Equal("product_update.not_found", (await AddAsync(new(id, "C", "Name", 1, []))).Error.Code);
            Assert.Equal(
                "product_update.not_found", (await UpdateAsync(new(id, product.VariantIds[0], "Name", 1, []))).Error.Code);
            Assert.Equal("product_update.not_found", (await RemoveAsync(id, product.VariantIds[0])).Error.Code);
        }
    }

    private async Task<Result<AddProductVariant.Response>> AddAsync(AddProductVariant.Command command)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new AddProductVariant.Handler(
                new EfCoreProductRepository(context),
                _outbox,
                new EfCoreUnitOfWork(context),
                NullLogger<AddProductVariant.Handler>.Instance,
                TimeProvider.System)
            .Handle(command, Ct);
    }

    private async Task<Result> UpdateAsync(UpdateProductVariant.Command command)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new UpdateProductVariant.Handler(
                new EfCoreProductRepository(context),
                new EfCoreUnitOfWork(context),
                NullLogger<UpdateProductVariant.Handler>.Instance,
                TimeProvider.System)
            .Handle(command, Ct);
    }

    private async Task<Result> RemoveAsync(long productId, long variantId)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new RemoveProductVariant.Handler(
                new EfCoreProductRepository(context),
                new EfCoreUnitOfWork(context),
                NullLogger<RemoveProductVariant.Handler>.Instance,
                TimeProvider.System)
            .Handle(new(productId, variantId), Ct);
    }

    private async Task<Product> LoadAsync(long productId)
    {
        await using var context = new ApplicationDbContext(_options);
        return (await new EfCoreProductRepository(context).GetWithDetailsAsync(productId, Ct))!;
    }

    private async Task<(long Id, long[] VariantIds, long[] ImageIds)> AddProductAsync(params string[] skus)
    {
        await using var context = new ApplicationDbContext(_options);
        var createdAt = Now;
        var product = Product.Create("Phone", null, "Acme", _categoryId, "VND", true, createdAt).Value;
        foreach (var sku in skus)
            product.AddVariant(ProductVariant.Create(sku, "Black", 100, 0, createdAt).Value, createdAt);
        for (var i = 1; i <= 2; i++)
            product.AddImage(ProductImage.Create(0, $"products/{i}", "image/png", 1, i == 1, i, createdAt).Value, createdAt);
        context.Add(product);
        await context.SaveChangesAsync(Ct);

        return (product.Id, [.. product.Variants.Select(v => v.Id)], [.. product.Images.Select(i => i.Id)]);
    }

    private static IEnumerable<long> ImagesOf(ProductVariant variant)
    {
        var images = variant.ImageAssignments.OrderBy(image => image.SortOrder).ToList();
        Assert.All(images, (image, index) => Assert.Equal((index + 1, index == 0), (image.SortOrder, image.IsPrimary)));
        return images.Select(image => image.ProductImageId);
    }

    private static void AssertVariantNotFound(Result result) =>
        Assert.Equal(("product_variant.not_found", ErrorType.NotFound), (result.Error.Code, result.Error.Type));

    private sealed class RecordingOutbox : IIntegrationEventOutbox
    {
        public List<IIntegrationEvent> Events { get; } = [];

        public void Add<TEvent>(TEvent @event, DateTimeOffset createdAt) where TEvent : IIntegrationEvent =>
            Events.Add(@event);
    }
}
