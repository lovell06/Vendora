using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Catalog.Application.Abstractions.Persistence;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Domain.Products;

namespace Vendora.UnitTests.Catalog;

public sealed class ProductVisibilityTests
{
    private const long ProductId = 5;

    private readonly Product _product =
        Product.Create("Phone", null, "Acme", 1, "VND", true, DateTimeOffset.UnixEpoch).Value;
    private readonly IProductRepository _products = Substitute.For<IProductRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public ProductVisibilityTests()
    {
        _products.GetByIdAsync(ProductId, Arg.Any<CancellationToken>()).Returns(_product);
    }

    [Fact]
    public async Task Product_can_be_hidden_and_shown_again()
    {
        Assert.True((await HideAsync(ProductId)).IsSuccess);
        Assert.False(_product.IsVisible);

        Assert.True((await ShowAsync(ProductId)).IsSuccess);
        Assert.True(_product.IsVisible);

        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Repeating_a_call_succeeds_and_changes_nothing()
    {
        await HideAsync(ProductId);
        var hiddenAt = _product.UpdatedAt;
        Assert.True((await HideAsync(ProductId)).IsSuccess);
        Assert.False(_product.IsVisible);
        Assert.Equal(hiddenAt, _product.UpdatedAt);

        await ShowAsync(ProductId);
        var shownAt = _product.UpdatedAt;
        Assert.True((await ShowAsync(ProductId)).IsSuccess);
        Assert.True(_product.IsVisible);
        Assert.Equal(shownAt, _product.UpdatedAt);
    }

    [Fact]
    public async Task Missing_product_is_not_found()
    {
        await AssertNotFoundAsync(await HideAsync(404), "product_hide.not_found");
        await AssertNotFoundAsync(await ShowAsync(404), "product_show.not_found");
    }

    [Fact]
    public async Task Deleted_product_is_not_found()
    {
        _product.Delete(DateTimeOffset.UnixEpoch);

        await AssertNotFoundAsync(await HideAsync(ProductId), "product_hide.not_found");
        await AssertNotFoundAsync(await ShowAsync(ProductId), "product_show.not_found");
        Assert.True(_product.IsVisible);
    }

    private Task<Result> HideAsync(long id) =>
        new HideProduct.Handler(_products, _unitOfWork, NullLogger<HideProduct.Handler>.Instance, TimeProvider.System)
            .Handle(new(id), TestContext.Current.CancellationToken);

    private Task<Result> ShowAsync(long id) =>
        new ShowProduct.Handler(_products, _unitOfWork, NullLogger<ShowProduct.Handler>.Instance, TimeProvider.System)
            .Handle(new(id), TestContext.Current.CancellationToken);

    private async Task AssertNotFoundAsync(Result result, string code)
    {
        Assert.Equal(code, result.Error.Code);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
