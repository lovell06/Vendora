namespace Vendora.Services.Ordering.Infrastructure.Queries;

public sealed class EfCoreListOrdersQueryService(ApplicationDbContext context) : ListOrders.IQueryService
{
    public async Task<ListOrders.Response> ExecuteAsync(
        ListOrders.Query query, IReadOnlyCollection<OrderStatus> statuses, CancellationToken ct)
    {
        var orders = context.Orders
            .AsNoTracking()
            .Where(o => o.UserId == query.UserId);

        if (statuses.Count > 0)
            orders = orders.Where(o => statuses.Contains(o.Status));

        var totalCount = await orders.CountAsync(ct);

        // The ID keeps orders placed at the same moment in one order, so that no page repeats or skips one.
        var items = await orders
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Skip((query.Page - 1) * query.Size)
            .Take(query.Size)
            .Select(o => new ListOrders.OrderSummaryDto(
                o.Id,
                o.Status.ToString(),
                o.Currency,
                o.Total,
                o.CreatedAt,
                o.Items
                    .OrderBy(i => i.Id)
                    .Select(i => new ListOrders.FirstItemDto(i.ProductId, i.VariantId, i.ProductName, i.VariantName))
                    .First(),
                o.Items.Count))
            .ToListAsync(ct);

        return new ListOrders.Response(items, query.Page, query.Size, totalCount);
    }
}
