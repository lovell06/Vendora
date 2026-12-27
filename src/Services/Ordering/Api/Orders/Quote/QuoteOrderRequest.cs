using Vendora.Services.Ordering.Application.Orders;

namespace Vendora.Services.Ordering.Api.Orders.Quote;

public sealed class QuoteOrderRequest
{
    public const string Pattern = "/quote";

    public required IReadOnlyList<long> ProductVariantIds { get; init; }

    public QuoteOrder.Query ToQuery() => new(ProductVariantIds);
}
