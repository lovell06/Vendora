using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vendora.BuildingBlocks.Results;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Catalog.Application.Abstractions.Persistence;
using Vendora.Services.Catalog.Application.Abstractions.Storage;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Domain.Categories;
using Vendora.Services.Catalog.Domain.Products;
using Vendora.Services.Catalog.Infrastructure.Persistence;
using Vendora.Services.Catalog.Infrastructure.Repositories;

namespace Vendora.IntegrationTests.Catalog;

public sealed class ProductImageTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    private readonly FakeStorage _storage = new();
    private DbContextOptions<ApplicationDbContext> _options = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await postgres.CreateDatabaseAsync(Ct))
            .Options;

        await using var context = new ApplicationDbContext(_options);
        await context.Database.MigrateAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Added_images_come_after_the_existing_ones()
    {
        var (id, images) = await AddProductAsync(imageCount: 2);

        var result = await AddAsync(id, Png(), Png());

        long[] expected = [.. images, .. result.Value.ImageIds];
        Assert.Equal(expected, await ImagesAsync(id, primaryId: images[0]));
        Assert.Equal(4, _storage.Keys.Count);
    }

    [Fact]
    public async Task Eleventh_image_is_refused_before_upload()
    {
        var (id, _) = await AddProductAsync(imageCount: 9);

        await AssertAddRejectedAsync(id, "product_creation.too_many_images", Png(), Png());
        Assert.True((await AddAsync(id, Png())).IsSuccess);
        await AssertAddRejectedAsync(id, "product_creation.too_many_images", Png());
    }

    [Fact]
    public async Task Bad_files_are_refused_before_upload()
    {
        var (id, _) = await AddProductAsync(imageCount: 1);

        await AssertAddRejectedAsync(id, "product_creation.images_empty");
        await AssertAddRejectedAsync(
            id, "product_creation.image_type_not_allowed", Png(), Png() with { ContentType = "image/gif" });
        await AssertAddRejectedAsync(id, "product_creation.image_empty", Png() with { SizeBytes = 0 });
        await AssertAddRejectedAsync(
            id, "product_creation.image_too_large", Png() with { SizeBytes = ProductImageFiles.MaxSizeBytes + 1 });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Uploaded_files_are_deleted_when_adding_fails(bool failOnSave)
    {
        var (id, images) = await AddProductAsync(imageCount: 1);
        var before = _storage.Keys.ToArray();
        _storage.FailOnUpload = failOnSave ? null : 2;

        await Assert.ThrowsAsync<InvalidOperationException>(() => AddAsync(id, failOnSave, Png(), Png()));

        Assert.Equal(before, _storage.Keys);
        Assert.Equal(images, await ImagesAsync(id, primaryId: images[0]));
    }

    [Fact]
    public async Task Images_can_be_reordered_and_given_another_primary()
    {
        var (id, images) = await AddProductAsync(imageCount: 3);
        var (a, b, c) = (images[0], images[1], images[2]);

        Assert.True((await ArrangeAsync(id, c, c, a, b)).IsSuccess);
        Assert.Equal([c, a, b], await ImagesAsync(id, primaryId: c));

        Assert.True((await ArrangeAsync(id, a, b, a, c)).IsSuccess);
        Assert.Equal([b, a, c], await ImagesAsync(id, primaryId: a));
    }

    [Fact]
    public async Task Primary_can_be_chosen_when_there_is_none()
    {
        var (id, images) = await AddProductAsync(imageCount: 2, withPrimary: false);

        Assert.True((await ArrangeAsync(id, images[1], images)).IsSuccess);

        Assert.Equal(images, await ImagesAsync(id, primaryId: images[1]));
    }

    [Fact]
    public async Task Order_must_name_every_image_of_the_product()
    {
        var (id, images) = await AddProductAsync(imageCount: 2);
        var (_, foreign) = await AddProductAsync(imageCount: 1);
        var (a, b) = (images[0], images[1]);

        Assert.Equal("product.cannot_reorder_images", (await ArrangeAsync(id, a, b)).Error.Code);
        Assert.Equal("product_image.not_found", (await ArrangeAsync(id, a, a, foreign[0])).Error.Code);
        Assert.Equal("product_image.not_found", (await ArrangeAsync(id, foreign[0], b, a)).Error.Code);

        Assert.Equal([a, b], await ImagesAsync(id, primaryId: a));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    public async Task Removing_an_image_closes_the_gap_and_keeps_one_primary(int removed, int expectedPrimary)
    {
        var (id, images) = await AddProductAsync(imageCount: 3);

        Assert.True((await RemoveAsync(id, images[removed])).IsSuccess);

        Assert.Equal(
            images.Where((_, index) => index != removed), await ImagesAsync(id, primaryId: images[expectedPrimary]));
        Assert.DoesNotContain($"seed/{id}/{removed + 1}", _storage.Keys);
        Assert.Equal(2, _storage.Keys.Count);
    }

    [Fact]
    public async Task Next_image_replaces_a_primary_in_the_middle()
    {
        var (id, images) = await AddProductAsync(imageCount: 3);
        await ArrangeAsync(id, images[1], images);

        await RemoveAsync(id, images[1]);

        Assert.Equal([images[0], images[2]], await ImagesAsync(id, primaryId: images[2]));
    }

    [Fact]
    public async Task Removed_image_is_taken_off_the_variants()
    {
        var (id, images) = await AddProductAsync(imageCount: 3);

        await RemoveAsync(id, images[0]);

        var assignments = Assert.Single((await LoadAsync(id)).Variants).ImageAssignments.OrderBy(i => i.SortOrder);
        Assert.Equal(
            [(images[1], 1, true), (images[2], 2, false)],
            assignments.Select(i => (i.ProductImageId, i.SortOrder, i.IsPrimary)));
    }

    [Fact]
    public async Task Last_and_unknown_images_cannot_be_removed()
    {
        var (id, images) = await AddProductAsync(imageCount: 1);
        var (_, foreign) = await AddProductAsync(imageCount: 2);

        var last = await RemoveAsync(id, images[0]);
        var unknown = await RemoveAsync(id, foreign[0]);

        Assert.Equal(("product.last_image", ErrorType.Conflict), (last.Error.Code, last.Error.Type));
        Assert.Equal(("product_image.not_found", ErrorType.NotFound), (unknown.Error.Code, unknown.Error.Type));
        Assert.Equal(3, _storage.Keys.Count);
    }

    [Fact]
    public async Task Image_is_removed_even_when_its_file_cannot_be_deleted()
    {
        var (id, images) = await AddProductAsync(imageCount: 2);
        _storage.FailOnDelete = true;

        Assert.True((await RemoveAsync(id, images[0])).IsSuccess);

        Assert.Equal([images[1]], await ImagesAsync(id, primaryId: images[1]));
    }

    [Fact]
    public async Task File_stays_when_the_removal_is_not_saved()
    {
        var (id, images) = await AddProductAsync(imageCount: 2);

        await Assert.ThrowsAsync<InvalidOperationException>(() => RemoveAsync(id, images[0], failOnSave: true));

        Assert.Equal(2, _storage.Keys.Count);
    }

    [Fact]
    public async Task Missing_or_deleted_product_is_not_found()
    {
        var (id, images) = await AddProductAsync(imageCount: 2);
        await using (var context = new ApplicationDbContext(_options))
        {
            (await context.Products.SingleAsync(Ct)).Delete(Now);
            await context.SaveChangesAsync(Ct);
        }

        foreach (var productId in new[] { id, id + 1 })
        {
            await AssertAddRejectedAsync(productId, "product_update.not_found", Png());
            Assert.Equal("product_update.not_found", (await ArrangeAsync(productId, images[0], images)).Error.Code);
            Assert.Equal("product_update.not_found", (await RemoveAsync(productId, images[0])).Error.Code);
        }
    }

    private static ProductImageUpload Png() => new(() => new MemoryStream([1]), "image/png", 1);

    private Task<Result<AddProductImages.Response>> AddAsync(long productId, params ProductImageUpload[] images) =>
        AddAsync(productId, failOnSave: false, images);

    private async Task<Result<AddProductImages.Response>> AddAsync(
        long productId, bool failOnSave, params ProductImageUpload[] images)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new AddProductImages.Handler(
                new EfCoreProductRepository(context),
                _storage,
                UnitOfWork(context, failOnSave),
                NullLogger<AddProductImages.Handler>.Instance,
                TimeProvider.System)
            .Handle(new(productId, images), Ct);
    }

    private async Task AssertAddRejectedAsync(long productId, string code, params ProductImageUpload[] images)
    {
        var before = _storage.Keys.ToArray();

        Assert.Equal(code, (await AddAsync(productId, images)).Error.Code);
        Assert.Equal(before, _storage.Keys);
    }

    private async Task<Result> ArrangeAsync(long productId, long primaryId, params long[] order)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new ArrangeProductImages.Handler(
                new EfCoreProductRepository(context),
                new EfCoreUnitOfWork(context),
                NullLogger<ArrangeProductImages.Handler>.Instance,
                TimeProvider.System)
            .Handle(new(productId, order, primaryId), Ct);
    }

    private async Task<Result> RemoveAsync(long productId, long imageId, bool failOnSave = false)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new RemoveProductImage.Handler(
                new EfCoreProductRepository(context),
                _storage,
                UnitOfWork(context, failOnSave),
                NullLogger<RemoveProductImage.Handler>.Instance,
                TimeProvider.System)
            .Handle(new(productId, imageId), Ct);
    }

    private static IUnitOfWork UnitOfWork(ApplicationDbContext context, bool failOnSave)
    {
        var unitOfWork = new EfCoreUnitOfWork(context);
        return failOnSave ? new FailingUnitOfWork(unitOfWork) : unitOfWork;
    }

    private async Task<Product> LoadAsync(long productId)
    {
        await using var context = new ApplicationDbContext(_options);
        return (await new EfCoreProductRepository(context).GetWithDetailsAsync(productId, Ct))!;
    }

    // The IDs in order, after checking that the order has no gaps and that only primaryId is primary.
    private async Task<IEnumerable<long>> ImagesAsync(long productId, long primaryId)
    {
        var images = (await LoadAsync(productId)).Images.OrderBy(image => image.SortOrder).ToList();
        Assert.Equal(Enumerable.Range(1, images.Count), images.Select(image => image.SortOrder));
        Assert.Equal(primaryId, Assert.Single(images, image => image.IsPrimary).Id);
        return images.Select(image => image.Id);
    }

    // The product has one variant that uses every image.
    private async Task<(long Id, long[] ImageIds)> AddProductAsync(int imageCount, bool withPrimary = true)
    {
        await using var context = new ApplicationDbContext(_options);
        var category = Category.Create($"{Guid.NewGuid():N}", Now).Value;
        context.Add(category);
        await context.SaveChangesAsync(Ct);

        var product = Product.Create("Phone", null, "Acme", category.Id, "VND", true, Now).Value;
        context.Add(product);
        await context.SaveChangesAsync(Ct);

        for (var i = 1; i <= imageCount; i++)
        {
            var key = $"seed/{product.Id}/{i}";
            _storage.Keys.Add(key);
            product.AddImage(ProductImage.Create(product.Id, key, "image/png", 1, withPrimary && i == 1, i, Now).Value, Now);
        }

        await context.SaveChangesAsync(Ct);

        long[] imageIds = [.. product.Images.Select(image => image.Id)];
        var variant = ProductVariant.Create($"SKU-{product.Id}", "Black", 100, product.Id, Now).Value;
        product.AddVariant(variant, Now);
        product.SetVariantImages(variant, imageIds, Now);
        await context.SaveChangesAsync(Ct);

        return (product.Id, imageIds);
    }

    private sealed class FailingUnitOfWork(IUnitOfWork inner) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("save failed");

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
            inner.BeginTransactionAsync(cancellationToken);
    }

    private sealed class FakeStorage : IObjectStorage
    {
        private int _uploads;

        public List<string> Keys { get; } = [];
        public int? FailOnUpload { get; set; }
        public bool FailOnDelete { get; set; }

        public Task<string> StoreAsync(Stream content, string contentType, string prefix, CancellationToken ct = default)
        {
            if (++_uploads == FailOnUpload)
                throw new InvalidOperationException("upload failed");

            var key = $"{prefix}/{Guid.NewGuid()}";
            Keys.Add(key);
            return Task.FromResult(key);
        }

        public Task<Stream?> ReadAsStreamAsync(string objectKey, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task DeleteIfExistsAsync(string objectKey, CancellationToken ct = default)
        {
            if (FailOnDelete)
                throw new InvalidOperationException("delete failed");

            Keys.Remove(objectKey);
            return Task.CompletedTask;
        }
    }
}
