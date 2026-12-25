using Vendora.BuildingBlocks.Results;
using Vendora.Services.Inventory.Domain.InventoryItems;

namespace Vendora.UnitTests.Inventory;

public sealed class AdjustStockTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    private readonly InventoryItem _item = InventoryItem.Create(1, 1, "SKU-1", Now).Value;

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Reason_is_required(string? reason)
    {
        Assert.Equal("inventory_adjustment.reason_required", Create(1, reason).Error.Code);
    }

    [Fact]
    public void Reason_is_trimmed_before_its_length_is_checked()
    {
        var longest = new string('a', 256);

        Assert.Equal(longest, Create(1, $"  {longest}  ").Value.Reason);
        Assert.Equal("inventory_adjustment.reason_too_long", Create(1, longest + "a").Error.Code);
    }

    [Fact]
    public void Change_of_zero_is_rejected()
    {
        Assert.Equal("inventory_item.quantity_change_cannot_be_zero", Create(0, "Count").Error.Code);
    }

    [Fact]
    public void Stock_can_go_down_to_what_is_reserved_but_not_below()
    {
        Assert.True(Adjust(10).IsSuccess);
        Assert.True(_item.Reserve(4, Now).IsSuccess);

        Assert.Equal("inventory_item.insufficient_available_stock", Adjust(-7).Error.Code);
        AssertStock(onHand: 10, 10);

        Assert.True(Adjust(-6).IsSuccess);
        AssertStock(onHand: 4, 10, -6);
        Assert.Equal(0, _item.AvailableQuantity);
    }

    [Fact]
    public void Extreme_changes_are_rejected_instead_of_wrapping_around()
    {
        Assert.True(Adjust(int.MaxValue).IsSuccess);

        Assert.Equal("inventory_item.quantity_too_large", Adjust(1).Error.Code);
        Assert.Equal("inventory_item.insufficient_available_stock", Adjust(int.MinValue).Error.Code);
        AssertStock(onHand: int.MaxValue, int.MaxValue);
    }

    // A rejected change must not leave a line in the history.
    private void AssertStock(int onHand, params int[] history)
    {
        Assert.Equal(onHand, _item.OnHandQuantity);
        Assert.Equal(history, _item.Adjustments.Select(adjustment => adjustment.QuantityChange));
    }

    private Result Adjust(int quantityChange) => _item.AdjustStock(Create(quantityChange, "Count").Value, Now);

    private static Result<InventoryAdjustment> Create(int quantityChange, string? reason) =>
        InventoryAdjustment.Create(1, quantityChange, reason, Guid.NewGuid(), Now);
}
