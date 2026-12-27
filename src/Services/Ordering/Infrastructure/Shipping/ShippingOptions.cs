namespace Vendora.Services.Ordering.Infrastructure.Shipping;

public sealed class ShippingOptions
{
    public const string SectionName = "Shipping";

    // Nullable, so that a missing amount is an error instead of free shipping.
    public decimal? FlatFee { get; init; }
    public decimal? FreeThreshold { get; init; }
}
