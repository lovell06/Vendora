using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Catalog.Application.Abstractions.Clients.Inventory;
using Vendora.Services.Catalog.Application.Products;

namespace Vendora.UnitTests.Catalog;

// The storefront queries.
public sealed class ProductQueryTests
{
    private readonly IInventoryClient _inventory = Substitute.For<IInventoryClient>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task List_asks_once_and_a_product_is_in_stock_when_any_variant_is()
    {
        SetStock(new() { [1] = 0, [2] = 3, [3] = 0 });

        var result = await ListAsync();

        Assert.Equal([(10, true), (11, false)], result.Value.Products.Select(p => (p.Id, p.InStock!.Value)));
        await _inventory.Received(1).ListAvailabilityAsync(
            Arg.Is<IReadOnlyCollection<long>>(ids => ids.SequenceEqual(new long[] { 1, 2, 3 })), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task List_is_still_returned_when_stock_cannot_be_read()
    {
        SetStockError(Error.Unexpected("server.error", "Down."));
        AssertUnknown(await ListAsync());

        // What HttpClient throws when Inventory is off, and when it is too slow.
        foreach (var exception in new Exception[] { new HttpRequestException(), new TaskCanceledException() })
        {
            _inventory.ListAvailabilityAsync(null!, Ct).ThrowsAsyncForAnyArgs(exception);
            AssertUnknown(await ListAsync());
        }

        static void AssertUnknown(Result<ListProducts.Response> result)
        {
            Assert.Equal(2, result.Value.Products.Count);
            Assert.All(result.Value.Products, product => Assert.Null(product.InStock));
        }
    }

    [Fact]
    public async Task List_stops_when_the_customer_has_left()
    {
        using var left = new CancellationTokenSource();
        await left.CancelAsync();
        _inventory.ListAvailabilityAsync(null!, Ct).ThrowsAsyncForAnyArgs(new TaskCanceledException());

        await Assert.ThrowsAsync<TaskCanceledException>(() => ListAsync(ct: left.Token));
    }

    [Theory]
    [InlineData(0, 24)]
    [InlineData(1, 0)]
    [InlineData(1, ListProducts.MaxSize + 1)]
    [InlineData(int.MaxValue, 24)]
    public async Task List_rejects_invalid_paging(int page, int size)
    {
        Assert.Equal("list_product.invalid_paging", (await ListAsync(page, size)).Error.Code);
    }

    [Fact]
    public async Task Detail_asks_once_for_all_variants()
    {
        SetStock(new() { [1] = 7, [2] = 0 });

        var result = await GetAsync();

        Assert.Equal(
            [(1L, true, 7), (2L, false, 0)],
            result.Value.Product.Variants.Select(v => (v.Id, v.InStock, v.AvailableQuantity)));
        await _inventory.ReceivedWithAnyArgs(1).ListAvailabilityAsync(null!, Ct);
    }

    [Fact]
    public async Task Detail_fails_when_stock_cannot_be_read()
    {
        var error = Error.Unexpected("server.error", "Down.");
        SetStockError(error);

        Assert.Equal(error, (await GetAsync()).Error);
    }

    private void SetStock(Dictionary<long, int> quantities) =>
        _inventory.ListAvailabilityAsync(null!, Ct)
            .ReturnsForAnyArgs(Result<IReadOnlyDictionary<long, int>>.Success(quantities));

    private void SetStockError(Error error) =>
        _inventory.ListAvailabilityAsync(null!, Ct)
            .ReturnsForAnyArgs(Result<IReadOnlyDictionary<long, int>>.Failure(error));

    private Task<Result<ListProducts.Response>> ListAsync(int page = 1, int size = 24, CancellationToken? ct = null)
    {
        var queries = Substitute.For<ListProducts.IQueryService>();
        queries.ExecuteAsync(null!, Ct).ReturnsForAnyArgs(new ListProducts.ProductPage(null, 2,
        [
            new(new(10, 1, "Phone", 100, 200, "VND", null, false), [1, 2]),
            new(new(11, 1, "Case", 100, 100, "VND", null, false), [3])
        ]));

        return new ListProducts.Handler(queries, _inventory, NullLogger<ListProducts.Handler>.Instance)
            .Handle(new(null, page, size), ct ?? Ct);
    }

    private Task<Result<GetProduct.Response>> GetAsync()
    {
        var queries = Substitute.For<GetProduct.IQueryService>();
        queries.ExecuteAsync(null!, Ct).ReturnsForAnyArgs(new GetProduct.ProductDto(
            10, "Phone", null, "Acme", new(1, "Phones"), "VND", "Active",
            [new(1, "A", "Black", 100, []), new(2, "B", "White", 200, [])], []));

        return new GetProduct.Handler(queries, _inventory).Handle(new(10), Ct);
    }
}
