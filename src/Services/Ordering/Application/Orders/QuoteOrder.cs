namespace Vendora.Services.Ordering.Application.Orders;

public static class QuoteOrder
{
    public sealed record Query(IReadOnlyList<long> ProductVariantIds) : IQuery<Response>;

    public sealed record Response(
        IReadOnlyList<QuotedItemDto> Items,
        decimal Subtotal,
        decimal ShippingFee,
        decimal FreeShippingThreshold,
        decimal Total,
        string Currency);

    public sealed record QuotedItemDto(
        long ProductId,
        long ProductVariantId,
        string Sku,
        string ProductName,
        string VariantName,
        decimal UnitPrice,
        int Quantity,
        decimal LineTotal);

    public sealed class Handler(
        CartPricer cartPricer,
        ShippingFeePolicy shippingFeePolicy) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            var pricingResult = await cartPricer.PriceAsync(query.ProductVariantIds, cancellationToken);
            if (pricingResult.IsFailure)
                return Result<Response>.Failure(pricingResult.Error);

            var pricing = pricingResult.Value;

            return Result<Response>.Success(new Response(
                Items:
                [
                    .. pricing.Items.Select(i => new QuotedItemDto(
                        i.ProductId, i.VariantId, i.Sku, i.ProductName, i.VariantName, i.UnitPrice, i.Quantity, i.SubTotal))
                ],
                pricing.Subtotal,
                pricing.ShippingFee,
                shippingFeePolicy.FreeThreshold,
                pricing.Total,
                pricing.Currency));
        }
    }
}
