using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Results;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Catalog.Application.Abstractions.Clients.Imaging;
using Vendora.Services.Catalog.Application.Abstractions.Persistence;
using Vendora.Services.Catalog.Application.Abstractions.Storage;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Domain.Categories;
using Vendora.Services.Catalog.Domain.Products;
using Vendora.Services.Catalog.Infrastructure.Persistence;
using Vendora.Services.Catalog.Infrastructure.Queries.Products;
using Vendora.Services.Catalog.Infrastructure.Repositories;

namespace Vendora.IntegrationTests.Catalog;

// One image with two files: the original and the version without its background.
public sealed class ProductImageCutoutTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Jpeg = "image/jpeg";
    private const string Png = "image/png";

    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection([new("AzureBlobStorage:PublicBaseUrl", "http://images")])
        .Build();

    private readonly FakeStorage _storage = new();
    private readonly FakeBackgroundRemover _imaging = new();
    private DbContextOptions<ApplicationDbContext> _options = null!;
    private int _categoryId;
    private int _products;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await postgres.CreateDatabaseAsync(Ct))
            .Options;

        await using var context = new ApplicationDbContext(_options);
        await context.Database.MigrateAsync(Ct);

        var category = Category.Create("Phones", DateTimeOffset.UtcNow).Value;
        context.Add(category);
        await context.SaveChangesAsync(Ct);
        _categoryId = category.Id;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Product_can_be_created_with_and_without_cutouts()
    {
        // Image 0 is shown without its background, image 1 keeps its cutout for later, image 2 has none.
        var id = await CreateAsync(Cutouts([1, 0], [0]), Jpeg, Jpeg, Jpeg);

        var images = await ImagesAsync(id);

        Assert.Equal([true, false, false], images.Select(image => image.UseCutout));
        Assert.Equal(["cutout 1", "cutout 0", null], images.Select(image => _storage.Read(image.CutoutObjectKey)));
        Assert.Equal(["image 0", "image 1", "image 2"], images.Select(image => _storage.Read(image.ObjectKey)));
        Assert.Equal([8L, 8L, null], images.Select(image => image.CutoutSizeBytes));
        Assert.Equal("image/webp", _storage.Files[images[0].CutoutObjectKey!].ContentType);
        Assert.Equal(5, _storage.Files.Count);
    }

    [Fact]
    public async Task Images_can_be_added_with_cutouts()
    {
        var id = await CreateAsync(null, Jpeg);

        Assert.True((await AddAsync(id, Cutouts([1], [1]), Jpeg, Jpeg)).IsSuccess);

        var images = await ImagesAsync(id);
        Assert.Equal([false, false, true], images.Select(image => image.UseCutout));
        Assert.Equal([null, null, "cutout 0"], images.Select(image => _storage.Read(image.CutoutObjectKey)));
    }

    [Fact]
    public async Task Transparent_original_is_its_own_cutout_and_is_deleted_once()
    {
        var id = await CreateAsync(Cutouts([], [1]), Jpeg, Png);

        var image = (await ImagesAsync(id))[1];
        Assert.True(image.UseCutout);
        Assert.Equal((image.ObjectKey, image.SizeBytes), (image.CutoutObjectKey, image.CutoutSizeBytes));
        Assert.Equal(2, _storage.Files.Count);

        Assert.True((await RemoveAsync(id, image.Id)).IsSuccess);
        Assert.Equal([image.ObjectKey], _storage.Deleted);
    }

    [Fact]
    public async Task Bad_cutouts_are_refused_before_upload()
    {
        var id = await CreateAsync(null, Jpeg);
        var valid = Cutouts([0], []);

        ProductCutoutUploads[] invalid =
        [
            valid with { ImageIndexes = [] },
            valid with { ImageIndexes = [2] },
            valid with { ImageIndexes = [-1] },
            Cutouts([0, 0], []),
            valid with { DisplayIndexes = [2] },
            valid with { DisplayIndexes = [0, 0] },
            // A JPEG always has a background.
            valid with { DisplayIndexes = [1] },
            valid with { Files = [valid.Files[0] with { ContentType = Png }] },
            valid with { Files = [valid.Files[0] with { SizeBytes = 0 }] },
            valid with { Files = [valid.Files[0] with { SizeBytes = ProductImageFiles.MaxCutoutSizeBytes + 1 }] }
        ];

        foreach (var cutouts in invalid)
        {
            var added = await AddAsync(id, cutouts, Jpeg, Jpeg);
            var created = await TryCreateAsync(cutouts, Jpeg, Jpeg);

            Assert.Equal(("product_creation.cutout_invalid", ErrorType.Validation), (added.Error.Code, added.Error.Type));
            Assert.Equal("product_creation.cutout_invalid", created.Error.Code);
        }

        Assert.Single(_storage.Files);
        Assert.True((await AddAsync(id, valid, Jpeg, Jpeg)).IsSuccess);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task Both_files_are_deleted_when_adding_fails(int? failOnUpload)
    {
        var id = await CreateAsync(null, Jpeg);
        var before = _storage.Files.Keys.ToArray();
        _storage.FailOnUpload(failOnUpload);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => AddAsync(id, Cutouts([0, 1], [0]), failOnSave: failOnUpload is null, Jpeg, Jpeg));

        Assert.Equal(before, _storage.Files.Keys);
        Assert.Single(await ImagesAsync(id));
    }

    [Fact]
    public async Task Removing_an_image_deletes_both_files()
    {
        var id = await CreateAsync(Cutouts([0, 1], [0]), Jpeg, Jpeg);
        var images = await ImagesAsync(id);

        Assert.True((await RemoveAsync(id, images[0].Id)).IsSuccess);

        Assert.Equal([images[0].ObjectKey, images[0].CutoutObjectKey!], _storage.Deleted);
        Assert.Equal([images[1].ObjectKey, images[1].CutoutObjectKey!], _storage.Files.Keys);
    }

    [Fact]
    public async Task Saved_image_gets_a_cutout_that_is_not_shown_yet()
    {
        var id = await CreateAsync(null, Jpeg);
        var imageId = (await ImagesAsync(id))[0].Id;
        _imaging.Answer = Result<byte[]?>.Success("first"u8.ToArray());

        Assert.True((await CutOutAsync(id, imageId)).IsSuccess);

        var image = (await ImagesAsync(id))[0];
        Assert.Equal((Jpeg, "image 0"), _imaging.Received);
        Assert.Equal(("first", 5L, false), (_storage.Read(image.CutoutObjectKey), image.CutoutSizeBytes, image.UseCutout));

        // Asking again replaces the file. The version on display stays the same.
        Assert.True((await ShowAsync(id, imageId, true)).IsSuccess);
        _imaging.Answer = Result<byte[]?>.Success("second"u8.ToArray());

        Assert.True((await CutOutAsync(id, imageId)).IsSuccess);

        var again = (await ImagesAsync(id))[0];
        Assert.Equal(("second", 6L, true), (_storage.Read(again.CutoutObjectKey), again.CutoutSizeBytes, again.UseCutout));
        Assert.Equal([image.CutoutObjectKey!], _storage.Deleted);
        Assert.Equal(2, _storage.Files.Count);
    }

    [Fact]
    public async Task Saved_transparent_image_keeps_its_only_file()
    {
        var id = await CreateAsync(null, Png);
        var image = (await ImagesAsync(id))[0];
        _imaging.Answer = Result<byte[]?>.Success(null);

        // The second time, the replaced cutout is the original, which must stay.
        for (var i = 0; i < 2; i++)
        {
            Assert.True((await CutOutAsync(id, image.Id)).IsSuccess);
            Assert.Equal(image.ObjectKey, (await ImagesAsync(id))[0].CutoutObjectKey);
        }

        Assert.Empty(_storage.Deleted);
        Assert.Single(_storage.Files);
    }

    [Fact]
    public async Task Failed_cutout_of_a_saved_image_changes_nothing()
    {
        var id = await CreateAsync(Cutouts([0], [0]), Jpeg);
        var before = (await ImagesAsync(id))[0];
        var files = _storage.Files.Keys.ToArray();

        var error = Error.Unavailable("product_image.cutout_unavailable", "Off.");
        _imaging.Answer = Result<byte[]?>.Failure(error);
        Assert.Equal(error, (await CutOutAsync(id, before.Id)).Error);

        _imaging.Answer = Result<byte[]?>.Success([1]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CutOutAsync(id, before.Id, failOnSave: true));

        Assert.Equal(before.CutoutObjectKey, (await ImagesAsync(id))[0].CutoutObjectKey);
        Assert.Equal(files, _storage.Files.Keys);

        _storage.Files.Remove(before.ObjectKey);
        Assert.Equal("product_image.file_not_found", (await CutOutAsync(id, before.Id)).Error.Code);
    }

    [Fact]
    public async Task Cutout_cannot_be_shown_before_there_is_one()
    {
        var id = await CreateAsync(null, Jpeg);
        var imageId = (await ImagesAsync(id))[0].Id;

        var result = await ShowAsync(id, imageId, true);

        Assert.Equal(("product_image.cutout_missing", ErrorType.Conflict), (result.Error.Code, result.Error.Type));
        Assert.True((await ShowAsync(id, imageId, false)).IsSuccess);
    }

    [Fact]
    public async Task Image_of_another_or_deleted_product_is_not_found()
    {
        var id = await CreateAsync(null, Jpeg);
        var other = await CreateAsync(Cutouts([0], [0]), Jpeg);
        var foreign = (await ImagesAsync(other))[0].Id;

        Assert.Equal("product_image.not_found", (await CutOutAsync(id, foreign)).Error.Code);
        Assert.Equal("product_image.not_found", (await ShowAsync(id, foreign, false)).Error.Code);

        await using (var context = new ApplicationDbContext(_options))
        {
            (await context.Products.SingleAsync(product => product.Id == other, Ct)).Delete(DateTimeOffset.UtcNow);
            await context.SaveChangesAsync(Ct);
        }

        Assert.Equal("product_update.not_found", (await CutOutAsync(other, foreign)).Error.Code);
        Assert.Equal("product_update.not_found", (await ShowAsync(other, foreign, false)).Error.Code);
        Assert.Null(_imaging.Received);
    }

    [Fact]
    public async Task Every_query_returns_the_version_on_display()
    {
        var id = await CreateAsync(Cutouts([0], []), Jpeg, Jpeg);
        var image = (await ImagesAsync(id))[0];
        var (original, cutout) = ($"http://images/{image.ObjectKey}", $"http://images/{image.CutoutObjectKey}");

        await AssertShownAsync(original, false);
        Assert.True((await ShowAsync(id, image.Id, true)).IsSuccess);
        await AssertShownAsync(cutout, true);
        Assert.True((await ShowAsync(id, image.Id, false)).IsSuccess);
        await AssertShownAsync(original, false);

        async Task AssertShownAsync(string url, bool isCutout)
        {
            await using var context = new ApplicationDbContext(_options);

            var listed = Assert.Single(
                (await new EfCoreListProductsQueryService(context, Configuration).ExecuteAsync(new(null, 1, 20), Ct))!.Rows);
            Assert.Equal((url, isCutout), (listed.Product.ImageUrl, listed.Product.ImageIsCutout));

            var managed = Assert.Single(
                (await new EfCoreListManagedProductsQueryService(context, Configuration).ExecuteAsync(new(1, 20), null, Ct)).Products);
            Assert.Equal((url, isCutout), (managed.ImageUrl, managed.ImageIsCutout));

            var detail = (await new EfCoreGetProductQueryService(context, Configuration).ExecuteAsync(new(id), Ct))!;
            var shown = detail.Images.Single(i => i.Id == image.Id);
            Assert.Equal((url, isCutout), (shown.Url, shown.IsCutout));

            // Variants name images by ID, so they follow the choice.
            Assert.Contains(image.Id, Assert.Single(detail.Variants).ImageIds);

            var images = (await new EfCoreGetManagedProductQueryService(context, Configuration).ExecuteAsync(new(id), Ct))!.Images;
            Assert.Equal(
                (url, isCutout, original, cutout),
                (images[0].Url, images[0].IsCutout, images[0].OriginalUrl, images[0].CutoutUrl));
            Assert.Equal((images[1].Url, false, null), (images[1].OriginalUrl, images[1].IsCutout, images[1].CutoutUrl));
        }
    }

    [Theory]
    [InlineData("use_cutout = TRUE")]
    [InlineData("cutout_object_key = 'products/1/x'")]
    [InlineData("cutout_size_bytes = 1")]
    public async Task Database_refuses_a_half_saved_cutout(string change)
    {
        await CreateAsync(null, Jpeg);
        await using var context = new ApplicationDbContext(_options);

#pragma warning disable EF1002 // The text comes from the test itself.
        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => context.Database.ExecuteSqlRawAsync($"UPDATE product_images SET {change}", Ct));
#pragma warning restore EF1002

        Assert.Equal("ck_product_images_cutout", exception.ConstraintName);
    }

    // Each file holds its own index, so that a test can see where it ends up.
    private static ProductCutoutUploads Cutouts(int[] imageIndexes, int[] displayIndexes) =>
        new([.. imageIndexes.Select((_, i) => Upload($"cutout {i}", "image/webp"))], imageIndexes, displayIndexes);

    private static ProductImageUpload Upload(string content, string contentType)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(content);
        return new ProductImageUpload(() => new MemoryStream(bytes), contentType, bytes.Length);
    }

    private async Task<long> CreateAsync(ProductCutoutUploads? cutouts, params string[] contentTypes)
    {
        var result = await TryCreateAsync(cutouts, contentTypes);
        Assert.True(result.IsSuccess);
        return result.Value.ProductId;
    }

    private async Task<Result<CreateProduct.Response>> TryCreateAsync(
        ProductCutoutUploads? cutouts, params string[] contentTypes)
    {
        await using var context = new ApplicationDbContext(_options);
        var images = contentTypes.Select((type, i) =>
        {
            var upload = Upload($"image {i}", type);
            return new CreateProduct.ProductImageUploadDto(upload.OpenReadStream, type, upload.SizeBytes, IsPrimary: i == 0);
        });

        return await new CreateProduct.Handler(
                new EfCoreProductRepository(context),
                new EfCoreCategoryRepository(context),
                new IgnoredOutbox(),
                _storage,
                new EfCoreUnitOfWork(context),
                NullLogger<CreateProduct.Handler>.Instance,
                TimeProvider.System)
            .Handle(
                new CreateProduct.Command(
                    "Phone", null, "Acme", _categoryId, "VND", IsVisible: true,
                    [new CreateProduct.ProductVariantDto { Sku = $"SKU-{++_products}", Name = "Black", Price = 100, ImageIndexes = [0] }],
                    [.. images],
                    cutouts),
                Ct);
    }

    private Task<Result<AddProductImages.Response>> AddAsync(
        long productId, ProductCutoutUploads cutouts, params string[] contentTypes) =>
        AddAsync(productId, cutouts, failOnSave: false, contentTypes);

    private async Task<Result<AddProductImages.Response>> AddAsync(
        long productId, ProductCutoutUploads cutouts, bool failOnSave, params string[] contentTypes)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new AddProductImages.Handler(
                new EfCoreProductRepository(context),
                _storage,
                UnitOfWork(context, failOnSave),
                NullLogger<AddProductImages.Handler>.Instance,
                TimeProvider.System)
            .Handle(new(productId, [.. contentTypes.Select((type, i) => Upload($"added {i}", type))], cutouts), Ct);
    }

    private async Task<Result> RemoveAsync(long productId, long imageId)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new RemoveProductImage.Handler(
                new EfCoreProductRepository(context),
                _storage,
                new EfCoreUnitOfWork(context),
                NullLogger<RemoveProductImage.Handler>.Instance,
                TimeProvider.System)
            .Handle(new(productId, imageId), Ct);
    }

    private async Task<Result> CutOutAsync(long productId, long imageId, bool failOnSave = false)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new AddProductImageCutout.Handler(
                new EfCoreProductRepository(context),
                _storage,
                _imaging,
                UnitOfWork(context, failOnSave),
                NullLogger<AddProductImageCutout.Handler>.Instance,
                TimeProvider.System)
            .Handle(new(productId, imageId), Ct);
    }

    private async Task<Result> ShowAsync(long productId, long imageId, bool useCutout)
    {
        await using var context = new ApplicationDbContext(_options);
        return await new ChangeProductImageDisplay.Handler(
                new EfCoreProductRepository(context),
                new EfCoreUnitOfWork(context),
                NullLogger<ChangeProductImageDisplay.Handler>.Instance,
                TimeProvider.System)
            .Handle(new(productId, imageId, useCutout), Ct);
    }

    private async Task<IReadOnlyList<ProductImage>> ImagesAsync(long productId)
    {
        await using var context = new ApplicationDbContext(_options);
        var product = await new EfCoreProductRepository(context).GetWithDetailsAsync(productId, Ct);
        return [.. product!.Images.OrderBy(image => image.SortOrder)];
    }

    private static IUnitOfWork UnitOfWork(ApplicationDbContext context, bool failOnSave)
    {
        var unitOfWork = new EfCoreUnitOfWork(context);
        return failOnSave ? new FailingUnitOfWork(unitOfWork) : unitOfWork;
    }

    private sealed class FailingUnitOfWork(IUnitOfWork inner) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("save failed");

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
            inner.BeginTransactionAsync(cancellationToken);
    }

    private sealed class IgnoredOutbox : IIntegrationEventOutbox
    {
        public void Add<TEvent>(TEvent @event, DateTimeOffset createdAt) where TEvent : IIntegrationEvent
        {
        }
    }

    private sealed class FakeBackgroundRemover : IImageBackgroundRemover
    {
        public Result<byte[]?> Answer { get; set; } = Result<byte[]?>.Success(null);
        public (string ContentType, string Content)? Received { get; private set; }

        public async Task<Result<byte[]?>> RemoveAsync(ProductImageUpload image, CancellationToken cancellationToken)
        {
            await using var content = image.OpenReadStream();
            Received = (image.ContentType, await new StreamReader(content).ReadToEndAsync(cancellationToken));
            return Answer;
        }
    }

    private sealed class FakeStorage : IObjectStorage
    {
        private int _uploadsUntilFailure = int.MaxValue;

        // In the order of the uploads.
        public OrderedDictionary<string, (string ContentType, byte[] Content)> Files { get; } = [];
        public List<string> Deleted { get; } = [];

        // Counts from now on. Null never fails.
        public void FailOnUpload(int? number) => _uploadsUntilFailure = number ?? int.MaxValue;

        public string? Read(string? key) =>
            key is null ? null : System.Text.Encoding.UTF8.GetString(Files[key].Content);

        public async Task<string> StoreAsync(
            Stream content, string contentType, string prefix, CancellationToken ct = default)
        {
            if (--_uploadsUntilFailure == 0)
                throw new InvalidOperationException("upload failed");

            var copy = new MemoryStream();
            await content.CopyToAsync(copy, ct);

            var key = $"{prefix}/{Guid.NewGuid()}";
            Files.Add(key, (contentType, copy.ToArray()));
            return key;
        }

        public Task<Stream?> ReadAsStreamAsync(string objectKey, CancellationToken ct = default) =>
            Task.FromResult<Stream?>(Files.TryGetValue(objectKey, out var file) ? new MemoryStream(file.Content) : null);

        public Task DeleteIfExistsAsync(string objectKey, CancellationToken ct = default)
        {
            Deleted.Add(objectKey);
            Files.Remove(objectKey);
            return Task.CompletedTask;
        }
    }
}
