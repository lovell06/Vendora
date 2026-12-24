using Microsoft.Extensions.Logging.Abstractions;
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
        _catalog.ProductExistsByIdAsync(VariantId, Arg.Any<CancellationToken>()).Returns(Result.Success());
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
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Unknown_variant_is_not_added()
    {
        _catalog.ProductExistsByIdAsync(VariantId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure(Error.NotFound("getting_product_variant.not_found", "Product variant not found")));

        var result = await AddAsync(1);

        Assert.Equal("getting_product_variant.not_found", result.Error.Code);
        Assert.Empty(_cart.Items);
    }

    private Task<Result> AddAsync(int quantity)
    {
        var handler = new AddCartItem.Handler(
            _carts, _unitOfWork, _catalog, NullLogger<AddCartItem.Handler>.Instance, TimeProvider.System);

        return handler.Handle(
            new AddCartItem.Command(UserId, VariantId, quantity),
            TestContext.Current.CancellationToken);
    }
}
