namespace Vendora.Services.Ordering.Domain.Orders;

// The only place that adds up an order. A quote and an order for the same items therefore show the same amounts.
public sealed class OrderPricing
{
    public const string SupportedCurrency = "VND";

    public IReadOnlyList<OrderItem> Items { get; }
    public decimal Subtotal { get; }
    public decimal ShippingFee { get; }
    public decimal Total => Subtotal + ShippingFee;
    public string Currency => SupportedCurrency;

    private OrderPricing(IReadOnlyList<OrderItem> items, decimal subtotal, decimal shippingFee)
    {
        Items = items;
        Subtotal = subtotal;
        ShippingFee = shippingFee;
    }

    public static Result<OrderPricing> Calculate(IReadOnlyList<OrderItem> items, ShippingFeePolicy shippingFeePolicy)
    {
        if (items.Count == 0)
            return Result<OrderPricing>.Failure(OrderErrors.EmptyItems);

        var subtotal = items.Sum(item => item.SubTotal);

        return Result<OrderPricing>.Success(new OrderPricing(items, subtotal, shippingFeePolicy.FeeFor(subtotal)));
    }
}
