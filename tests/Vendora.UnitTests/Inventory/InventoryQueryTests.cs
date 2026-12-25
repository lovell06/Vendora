using NSubstitute;
using Vendora.Services.Inventory.Application.InventoryItems;

namespace Vendora.UnitTests.Inventory;

public sealed class InventoryQueryTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(int.MaxValue, 100)]
    public async Task Paging_out_of_range_is_rejected(int page, int size)
    {
        var items = await new ListInventoryItems.Handler(Substitute.For<ListInventoryItems.IQueryService>())
            .Handle(new(page, size), Ct);
        var adjustments = await new ListInventoryAdjustments.Handler(Substitute.For<ListInventoryAdjustments.IQueryService>())
            .Handle(new(1, page, size), Ct);

        Assert.Equal("inventory.invalid_paging", items.Error.Code);
        Assert.Equal("inventory.invalid_paging", adjustments.Error.Code);
    }

    [Fact]
    public async Task Availability_answers_once_for_every_variant_and_zero_for_unknown_ones()
    {
        var queries = Substitute.For<ListAvailability.IQueryService>();
        queries.ExecuteAsync(default!, Ct).ReturnsForAnyArgs(new Dictionary<long, int> { [1] = 5 });

        var result = await new ListAvailability.Handler(queries).Handle(new([2, 1, 2]), Ct);

        Assert.Equal([new(2, 0), new(1, 5)], result.Value.Variants);
    }

    [Fact]
    public async Task Availability_takes_at_most_one_hundred_variants()
    {
        var queries = Substitute.For<ListAvailability.IQueryService>();
        queries.ExecuteAsync(default!, Ct).ReturnsForAnyArgs(new Dictionary<long, int>());
        var handler = new ListAvailability.Handler(queries);

        Assert.True((await handler.Handle(new([.. Enumerable.Range(1, 100).Select(id => (long)id)]), Ct)).IsSuccess);
        Assert.Equal(
            "inventory_availability.too_many_variants",
            (await handler.Handle(new([.. Enumerable.Range(1, 101).Select(id => (long)id)]), Ct)).Error.Code);
    }
}
