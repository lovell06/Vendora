namespace Vendora.Services.Ordering.Domain.Orders;

// One fee for every address, waived when the subtotal reaches the threshold.
public sealed record ShippingFeePolicy
{
    public decimal FlatFee { get; }
    public decimal FreeThreshold { get; }

    public ShippingFeePolicy(decimal flatFee, decimal freeThreshold)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(flatFee);
        ArgumentOutOfRangeException.ThrowIfNegative(freeThreshold);

        FlatFee = flatFee;
        FreeThreshold = freeThreshold;
    }

    public decimal FeeFor(decimal subtotal) => subtotal >= FreeThreshold ? 0 : FlatFee;
}
