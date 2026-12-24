using NSubstitute;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Catalog.Application.Abstractions.Clients.Inventory;
using Vendora.Services.Catalog.Application.Products;

namespace Vendora.UnitTests.Catalog;

public sealed class ManagedProductQueryTests
{
    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, ListManagedProducts.MaxSize + 1)]
    [InlineData(int.MaxValue, 20)]
    public async Task Invalid_paging_is_rejected(int page, int size)
    {
        await AssertRejectedAsync(new(page, size), "product_management.invalid_paging");
    }

    [Theory]
    [InlineData("sold")]
    [InlineData("1")]
    public async Task Unknown_state_is_rejected(string state)
    {
        await AssertRejectedAsync(new(1, 20, State: state), "product_management.invalid_state");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("visible", ListManagedProducts.ProductState.Visible)]
    [InlineData("hidden", ListManagedProducts.ProductState.Hidden)]
    [InlineData("discontinued", ListManagedProducts.ProductState.Discontinued)]
    [InlineData("Deleted", ListManagedProducts.ProductState.Deleted)]
    public async Task State_is_passed_on_in_any_case(string? text, ListManagedProducts.ProductState? state)
    {
        var query = new ListManagedProducts.Query(1, 20, State: text);
        var response = new ListManagedProducts.Response(1, 0, []);
        var queries = Substitute.For<ListManagedProducts.IQueryService>();
        queries.ExecuteAsync(query, state, Arg.Any<CancellationToken>()).Returns(response);

        var result = await new ListManagedProducts.Handler(queries)
            .Handle(query, TestContext.Current.CancellationToken);

        Assert.Same(response, result.Value);
    }

    [Fact]
    public async Task Detail_reports_stock_and_treats_a_variant_without_stock_record_as_out_of_stock()
    {
        var inventory = Substitute.For<IInventoryClient>();
        inventory.CheckAvailabilityAsync(1, Arg.Any<CancellationToken>()).Returns(
            Result<CheckAvailabilityResult>.Success(new() { IsAvailable = true, AvailableQuantity = 7 }));
        inventory.CheckAvailabilityAsync(2, Arg.Any<CancellationToken>()).Returns(
            Result<CheckAvailabilityResult>.Failure(Error.NotFound("inventory.not_found", "No record.")));

        var result = await GetAsync(inventory);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [(1L, true, 7), (2L, false, 0)],
            result.Value.Product.Variants.Select(v => (v.Id, v.InStock, v.AvailableQuantity)));
    }

    [Fact]
    public async Task Detail_fails_when_stock_cannot_be_read()
    {
        var error = Error.Unexpected("inventory.unavailable", "Down.");
        var inventory = Substitute.For<IInventoryClient>();
        inventory.CheckAvailabilityAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(Result<CheckAvailabilityResult>.Failure(error));

        Assert.Equal(error, (await GetAsync(inventory)).Error);
    }

    private static Task<Result<GetManagedProduct.Response>> GetAsync(IInventoryClient inventory)
    {
        var product = new GetManagedProduct.ProductDto(
            5, "Phone", null, "Acme", new(1, "Phones"), "VND", "Active", false,
            DateTimeOffset.UnixEpoch, null, null,
            [new(1, "A", "Black", 100, null, []), new(2, "B", "White", 100, null, [])],
            []);
        var queries = Substitute.For<GetManagedProduct.IQueryService>();
        queries.ExecuteAsync(new(5), Arg.Any<CancellationToken>()).Returns(product);

        return new GetManagedProduct.Handler(queries, inventory)
            .Handle(new(5), TestContext.Current.CancellationToken);
    }

    private static async Task AssertRejectedAsync(ListManagedProducts.Query query, string code)
    {
        var queries = Substitute.For<ListManagedProducts.IQueryService>();

        var result = await new ListManagedProducts.Handler(queries)
            .Handle(query, TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        await queries.DidNotReceiveWithAnyArgs().ExecuteAsync(null!, null, TestContext.Current.CancellationToken);
    }
}
