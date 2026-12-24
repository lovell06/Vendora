using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Catalog.Application.Abstractions.Persistence;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Domain.Categories;
using Vendora.Services.Catalog.Domain.Products;

namespace Vendora.UnitTests.Catalog;

public sealed class UpdateProductTests
{
    private const long ProductId = 5;

    private readonly Product _product =
        Product.Create("Phone", "Old", "Acme", 1, "VND", true, DateTimeOffset.UnixEpoch).Value;
    private readonly IProductRepository _products = Substitute.For<IProductRepository>();
    private readonly ICategoryRepository _categories = Substitute.For<ICategoryRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public UpdateProductTests()
    {
        _products.GetByIdAsync(ProductId, Arg.Any<CancellationToken>()).Returns(_product);
        _categories.ExistsByIdAsync(2, Arg.Any<CancellationToken>()).Returns(true);
    }

    [Fact]
    public async Task Valid_update_is_saved()
    {
        var result = await UpdateAsync(new(ProductId, "Tablet", null, "Other", 2));

        Assert.True(result.IsSuccess);
        Assert.Equal("Tablet", _product.Name);
        Assert.Null(_product.Description);
        Assert.Equal("Other", _product.Brand);
        Assert.Equal(2, _product.CategoryId);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Missing_product_is_not_found()
    {
        var result = await UpdateAsync(new(404, "Tablet", null, "Other", 2));

        await AssertRejectedAsync(result, "product_update.not_found", ErrorType.NotFound);
    }

    [Fact]
    public async Task Deleted_product_is_not_found()
    {
        _product.Delete(DateTimeOffset.UnixEpoch);

        var result = await UpdateAsync(new(ProductId, "Tablet", null, "Other", 2));

        await AssertRejectedAsync(result, "product_update.not_found", ErrorType.NotFound);
    }

    [Fact]
    public async Task Unknown_category_is_rejected()
    {
        var result = await UpdateAsync(new(ProductId, "Tablet", null, "Other", 99));

        await AssertRejectedAsync(result, "product_creation.category_is_not_exists", ErrorType.Validation);
    }

    [Theory]
    [InlineData(" ", "Other")]
    [InlineData("Tablet", " ")]
    public async Task Broken_rule_is_returned_and_nothing_is_saved(string name, string brand)
    {
        var result = await UpdateAsync(new(ProductId, name, null, brand, 2));

        Assert.True(result.IsFailure);
        await AssertRejectedAsync(result, result.Error.Code, ErrorType.Validation);
    }

    private Task<Result> UpdateAsync(UpdateProduct.Command command) =>
        new UpdateProduct.Handler(
                _products, _categories, _unitOfWork, NullLogger<UpdateProduct.Handler>.Instance, TimeProvider.System)
            .Handle(command, TestContext.Current.CancellationToken);

    private async Task AssertRejectedAsync(Result result, string code, ErrorType type)
    {
        Assert.Equal(code, result.Error.Code);
        Assert.Equal(type, result.Error.Type);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
