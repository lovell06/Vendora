namespace Vendora.Services.Inventory.Domain.StockReservations;

public sealed class StockReservationItem
{
    public long OrderId { get; }
    public long ProductVariantId { get; }
    public int Quantity { get; }

    internal StockReservationItem(long orderId, long productVariantId, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        OrderId = orderId;
        ProductVariantId = productVariantId;
        Quantity = quantity;
    }
}
