namespace Vendora.Services.Ordering.Application.Orders;

// Prices the selected items of the signed-in customer's cart, for a quote as well as for an order.
// Quantities come from the cart and prices from Catalog, never from the request.
public sealed class CartPricer(
    ICartServiceClient cartServiceClient,
    ICatalogServiceClient catalogServiceClient,
    ShippingFeePolicy shippingFeePolicy,
    ILogger<CartPricer> logger)
{
    public async Task<Result<OrderPricing>> PriceAsync(IReadOnlyList<long> productVariantIds, CancellationToken ct)
    {
        // Cart answers "not found in cart" when an ID is repeated.
        var cartResult = await cartServiceClient.GetSelectedItems([.. productVariantIds.Distinct()], ct);
        if (cartResult.IsFailure)
            return Result<OrderPricing>.Failure(cartResult.Error);

        var cartItems = cartResult.Value.Items;

        var variantsResult = await catalogServiceClient.GetProductVariantsInfoAsync(
            [.. cartItems.Select(i => i.ProductVariantId)], ct);
        if (variantsResult.IsFailure)
            return Result<OrderPricing>.Failure(variantsResult.Error);

        var variants = variantsResult.Value.ProductVariants.ToDictionary(v => v.VariantId);

        var missingIds = cartItems.Select(i => i.ProductVariantId).Where(id => !variants.ContainsKey(id)).ToList();
        if (missingIds.Count > 0)
        {
            logger.LogWarning("Catalog did not return variants {VariantIds}, which are in a cart.", missingIds);
            return Result<OrderPricing>.Failure(Errors.ProductNotFound);
        }

        var unavailableIds = variants.Values.Where(v => !v.IsPurchasable).Select(v => v.VariantId).ToList();
        if (unavailableIds.Count > 0)
            return Result<OrderPricing>.Failure(Errors.ItemUnavailable(unavailableIds));

        // The shipping fee is in this currency too, so one other currency for the whole cart is just as wrong as two.
        if (variants.Values.Any(v => v.Currency != OrderPricing.SupportedCurrency))
            return Result<OrderPricing>.Failure(Errors.InvalidCurrencyTypeCount);

        var orderItems = new List<OrderItem>();
        foreach (var cartItem in cartItems)
        {
            var variant = variants[cartItem.ProductVariantId];

            var orderItemResult = OrderItem.Create(
                productId: variant.ProductId,
                variantId: variant.VariantId,
                sku: variant.Sku,
                productName: variant.ProductName,
                variantName: variant.VariantName,
                quantity: cartItem.Quantity,
                unitPrice: variant.Price);

            if (orderItemResult.IsFailure)
                return Result<OrderPricing>.Failure(orderItemResult.Error);

            orderItems.Add(orderItemResult.Value);
        }

        return OrderPricing.Calculate(orderItems, shippingFeePolicy);
    }

    public static class Errors
    {
        public static readonly Error InvalidCurrencyTypeCount = new()
        {
            Code = "placing_order.currency_type_count",
            Message = "Every item in an order must be priced in VND.",
            Type = ErrorType.Validation
        };

        public static readonly Error ProductNotFound = new()
        {
            Code = "placing_order.product_not_found",
            Message = "Not found product.",
            Type = ErrorType.NotFound
        };

        public static Error ItemUnavailable(IEnumerable<long> productVariantIds) => new()
        {
            Code = "placing_order.item_unavailable",
            Message = "Some items are no longer for sale.",
            Type = ErrorType.Conflict,
            FieldErrors = new Dictionary<string, string[]>
            {
                ["productVariantIds"] = [.. productVariantIds.Select(id => id.ToString())]
            }
        };
    }
}
