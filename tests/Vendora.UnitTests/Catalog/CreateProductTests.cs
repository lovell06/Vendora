using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Catalog.Application.Abstractions.Persistence;
using Vendora.Services.Catalog.Application.Abstractions.Storage;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Domain.Categories;
using Vendora.Services.Catalog.Domain.Products;

namespace Vendora.UnitTests.Catalog;

public sealed class CreateProductTests
{
    private readonly IProductRepository _products = Substitute.For<IProductRepository>();
    private readonly ICategoryRepository _categories = Substitute.For<ICategoryRepository>();
    private readonly IObjectStorage _storage = Substitute.For<IObjectStorage>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public CreateProductTests()
    {
        _categories.ExistsByIdAsync(1, Arg.Any<CancellationToken>()).Returns(true);
        _storage.StoreAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("products/0/a", "products/0/b");
    }

    [Fact]
    public async Task Valid_product_is_created()
    {
        var result = await CreateAsync(Command(Variant("A", 1), Variant("B", 2)));

        Assert.True(result.IsSuccess);
        await _storage.DidNotReceiveWithAnyArgs().DeleteIfExistsAsync("", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Product_without_variants_is_rejected_before_upload() =>
        await AssertRejectedAsync(Command(), "product_creation.variants_empty", ErrorType.Validation);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Price_that_is_not_positive_is_rejected_before_upload(int price) =>
        await AssertRejectedAsync(
            Command(Variant("A", 1), Variant("B", price)),
            "product_variant.price_must_be_positive",
            ErrorType.Validation);

    [Fact]
    public async Task Duplicate_sku_is_rejected_before_upload() =>
        await AssertRejectedAsync(
            Command(Variant("A", 1), Variant(" A ", 2)), "product_variant.exists_by_sku", ErrorType.Conflict);

    [Fact]
    public async Task Other_currency_is_rejected_before_upload() =>
        await AssertRejectedAsync(
            Command(Variant("A", 1)) with { Currency = "USD" },
            "product.currency_not_supported",
            ErrorType.Validation);

    [Fact]
    public async Task Uploaded_images_are_removed_when_saving_fails()
    {
        // The first save inserts the product; the second one runs after the upload.
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => 1, _ => throw new InvalidOperationException("save failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(Command(Variant("A", 1))));

        await _storage.Received(1).DeleteIfExistsAsync("products/0/a", Arg.Any<CancellationToken>());
        await _storage.Received(1).DeleteIfExistsAsync("products/0/b", Arg.Any<CancellationToken>());
    }

    private async Task AssertRejectedAsync(CreateProduct.Command command, string code, ErrorType type)
    {
        var result = await CreateAsync(command);

        Assert.Equal(code, result.Error.Code);
        Assert.Equal(type, result.Error.Type);
        Assert.Empty(_storage.ReceivedCalls());
        Assert.Empty(_unitOfWork.ReceivedCalls());
    }

    private Task<Result<CreateProduct.Response>> CreateAsync(CreateProduct.Command command) =>
        new CreateProduct.Handler(
                _products,
                _categories,
                Substitute.For<IIntegrationEventOutbox>(),
                _storage,
                _unitOfWork,
                NullLogger<CreateProduct.Handler>.Instance,
                TimeProvider.System)
            .Handle(command, TestContext.Current.CancellationToken);

    private static CreateProduct.Command Command(params CreateProduct.ProductVariantDto[] variants) =>
        new("Phone", null, "Acme", 1, "VND", true, variants, [Image(true), Image(false)]);

    private static CreateProduct.ProductVariantDto Variant(string sku, decimal price) =>
        new() { Sku = sku, Name = "Black", Price = price, ImageIndexes = [0] };

    private static CreateProduct.ProductImageUploadDto Image(bool isPrimary) =>
        new(() => new MemoryStream([1]), "image/png", 1, isPrimary);
}
