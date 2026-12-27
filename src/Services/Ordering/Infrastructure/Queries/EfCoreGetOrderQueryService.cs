namespace Vendora.Services.Ordering.Infrastructure.Queries;

public sealed class EfCoreGetOrderQueryService(ApplicationDbContext context) : GetOrder.IQueryService
{
    public async Task<GetOrder.Response?> ExecuteAsync(GetOrder.Query query, CancellationToken ct)
    {
        // One query, so that the status always matches the last line of the history.
        var order = await context.Orders
            .AsNoTracking()
            .AsSingleQuery()
            .Where(o => o.UserId == query.UserId && o.Id == query.OrderId)
            .Select(o => new GetOrder.OrderDetailDto(
                o.Id,
                o.Status.ToString(),
                o.Status.CanBeCancelledByCustomer(),
                o.CancelReason,
                o.Currency,
                o.Subtotal,
                o.ShippingFee,
                o.Total,
                o.PaymentMethod.ToString(),
                o.PaymentStatus.ToString(),
                o.PaymentExpiresAt,
                o.PaidAt,
                o.Carrier,
                o.TrackingCode,
                o.CreatedAt,
                o.ShippingAddress == null
                    ? null
                    : new GetOrder.ShippingAddressDto(
                        o.ShippingAddress.RecipientName,
                        o.ShippingAddress.PhoneNumber,
                        o.ShippingAddress.Province,
                        o.ShippingAddress.District,
                        o.ShippingAddress.Ward,
                        o.ShippingAddress.Street,
                        o.ShippingAddress.Note),
                o.Items
                    .OrderBy(i => i.Id)
                    .Select(i => new GetOrder.OrderItemDto(
                        i.ProductId, i.VariantId, i.Sku, i.ProductName, i.VariantName, i.UnitPrice, i.Quantity, i.SubTotal))
                    .ToList(),
                o.StatusHistory
                    .OrderBy(change => change.Id)
                    .Select(change => new GetOrder.StatusChangeDto(change.ToStatus.ToString(), change.Note, change.OccurredAt))
                    .ToList()))
            .SingleOrDefaultAsync(ct);

        return order is null ? null : new GetOrder.Response(order);
    }
}
