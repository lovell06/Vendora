using Vendora.Services.Inventory.Domain.StockReservations;

namespace Vendora.UnitTests.Inventory;

public sealed class StockReservationTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void A_reservation_records_the_order_and_compares_all_quantities_regardless_of_order()
    {
        var quantities = new Dictionary<long, int> { [10] = 2, [20] = 3 };
        var reservation = StockReservation.Create(7, quantities, Now);

        Assert.Equal(7, reservation.OrderId);
        Assert.Equal(StockReservationStatus.Active, reservation.Status);
        Assert.Equal(Now, reservation.CreatedAt);
        Assert.Null(reservation.UpdatedAt);
        Assert.All(reservation.Items, item => Assert.Equal(7, item.OrderId));

        Assert.True(reservation.HasSameItems(new Dictionary<long, int> { [20] = 3, [10] = 2 }));
        Assert.False(reservation.HasSameItems(new Dictionary<long, int> { [10] = 2 }));
        Assert.False(reservation.HasSameItems(new Dictionary<long, int> { [10] = 2, [20] = 4 }));
        Assert.False(reservation.HasSameItems(new Dictionary<long, int> { [10] = 2, [30] = 3 }));
    }

    [Fact]
    public void Releasing_keeps_the_original_items_and_time_of_first_release()
    {
        var reservation = StockReservation.Create(7, new Dictionary<long, int> { [10] = 2 }, Now);

        Assert.True(reservation.TryRelease(Now.AddMinutes(1)));
        Assert.False(reservation.TryRelease(Now.AddMinutes(2)));

        Assert.Equal(StockReservationStatus.Released, reservation.Status);
        Assert.Equal(Now.AddMinutes(1), reservation.UpdatedAt);
        var item = Assert.Single(reservation.Items);
        Assert.Equal((10L, 2), (item.ProductVariantId, item.Quantity));
    }

    [Fact]
    public void An_early_release_closes_the_order_without_items()
    {
        var reservation = StockReservation.CreateReleased(7, Now);

        Assert.Equal(StockReservationStatus.Released, reservation.Status);
        Assert.Empty(reservation.Items);
        Assert.False(reservation.TryRelease(Now.AddMinutes(1)));
        Assert.Null(reservation.UpdatedAt);
    }

    [Fact]
    public void An_active_reservation_requires_a_positive_order_id_and_at_least_one_item()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StockReservation.Create(0, new Dictionary<long, int> { [10] = 1 }, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StockReservation.Create(1, new Dictionary<long, int>(), Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Each_reserved_quantity_must_be_positive(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StockReservation.Create(1, new Dictionary<long, int> { [10] = quantity }, Now));
    }
}
