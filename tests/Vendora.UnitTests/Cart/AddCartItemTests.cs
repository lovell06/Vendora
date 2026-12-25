using NSubstitute;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Cart.Application.Abstractions.Clients;
using Vendora.Services.Cart.Application.Abstractions.Persistence;
using Vendora.Services.Cart.Application.Carts;
using Vendora.Services.Cart.Domain.Carts;
using CartAggregate = Vendora.Services.Cart.Domain.Carts.Cart;

namespace Vendora.UnitTests.Cart;

public sealed class AddCartItemTests
{
    private const long VariantId = 7;
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly CartAggregate _cart = CartAggregate.Create(UserId, DateTimeOffset.UnixEpoch);
    private readonly ICartRepository _carts = Substitute.For<ICartRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICatalogServiceClient _catalog = Substitute.For<ICatalogServiceClient>();

    public AddCartItemTests()
    {
        _carts.GetWithItemsAsync(UserId, Arg.Any<CancellationToken>()).Returns(_cart);
        _unitOfWork.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
        SetVariant(isPurchasable: true);
    }

    [Fact]
    public async Task Adding_the_same_variant_again_adds_up_the_quantity()
    {
        await AddAsync(2);
        await AddAsync(3);

        var item = Assert.Single(_cart.Items);
        Assert.Equal(5, item.Quantity);
    }

    [Fact]
    public async Task Quantity_below_one_is_rejected_for_a_new_item()
    {
        var result = await AddAsync(0);

        Assert.Equal("cart.quantity_must_be_positive", result.Error.Code);
        Assert.Empty(_cart.Items);
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task Quantity_below_one_is_rejected_for_an_existing_item()
    {
        await AddAsync(2);
        _unitOfWork.ClearReceivedCalls();

        var result = await AddAsync(0);

        Assert.Equal("cart.quantity_must_be_positive", result.Error.Code);
        Assert.Equal(2, Assert.Single(_cart.Items).Quantity);
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task Variant_that_is_not_on_sale_is_not_added()
    {
        SetVariant(isPurchasable: false);

        var result = await AddAsync(1);

        Assert.Equal(("cart.item_unavailable", ErrorType.Conflict), (result.Error.Code, result.Error.Type));
        Assert.Empty(_cart.Items);
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task Missing_cart_is_not_found()
    {
        _carts.GetWithItemsAsync(UserId, Arg.Any<CancellationToken>()).Returns((CartAggregate?)null);

        var result = await AddAsync(1);

        Assert.Equal(("cart_add_item.not_found", ErrorType.NotFound), (result.Error.Code, result.Error.Type));
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task Unknown_variant_is_not_added()
    {
        _catalog.GetVariantAsync(VariantId, Arg.Any<CancellationToken>())
            .Returns(Result<CatalogVariant>.Failure(Error.NotFound("getting_product_variant.not_found", "Product variant not found")));

        var result = await AddAsync(1);

        Assert.Equal("getting_product_variant.not_found", result.Error.Code);
        Assert.Empty(_cart.Items);
    }

    private void SetVariant(bool isPurchasable) =>
        _catalog.GetVariantAsync(VariantId, Arg.Any<CancellationToken>())
            .Returns(Result<CatalogVariant>.Success(new CatalogVariant { IsPurchasable = isPurchasable }));

    private async Task AssertNotSavedAsync() =>
        await _unitOfWork.DidNotReceiveWithAnyArgs().TrySaveChangesAsync(TestContext.Current.CancellationToken);

    private Task<Result> AddAsync(int quantity)
    {
        var handler = new AddCartItem.Handler(
            _carts, _unitOfWork, _catalog, TimeProvider.System);

        return handler.Handle(
            new AddCartItem.Command(UserId, VariantId, quantity),
            TestContext.Current.CancellationToken);
    }
}
