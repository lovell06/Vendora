using Npgsql;

namespace Vendora.Services.Ordering.Infrastructure.Repositories;

public sealed class EfCoreOrderRepository(ApplicationDbContext context) : IOrderRepository
{
    public Task<Order?> GetByIdempotencyKeyAsync(Guid userId, string key, CancellationToken ct) =>
        context.Orders.AsNoTracking()
            .SingleOrDefaultAsync(o => o.UserId == userId && o.IdempotencyKey == key, ct);

    public async Task<bool> TryInsertAsync(Order order, CancellationToken ct)
    {
        context.Orders.Add(order);
        try
        {
            await context.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_orders_user_id_idempotency_key"
        })
        {
            // Discard the failed insert, including its items and initial history entry.
            context.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<Order?> GetAsync(long orderId, CancellationToken ct)
    {
        return await context.Orders
            .SingleOrDefaultAsync(o => o.Id == orderId, ct);
    }

    public async Task<Order?> GetWithItemAsync(long orderId, CancellationToken ct)
    {
        return await context.Orders
            .Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.Id == orderId, ct);
    }

    public async Task<Order?> TryGetForUpdateAsync(long orderId, CancellationToken ct)
    {
        // Lock first, then read: EF Core gets the address column names wrong when a raw query returns the order.
        var locked = await context.Database
            .SqlQuery<long>($"SELECT id FROM orders WHERE id = {orderId} FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct);

        return locked is [] ? null : await GetAsync(orderId, ct);
    }

    public Task<List<long>> ListIdsAsync(
        OrderStatus status, DateTimeOffset createdBefore, long afterId, int limit, CancellationToken ct)
    {
        return context.Orders
            .Where(o => o.Status == status && o.CreatedAt < createdBefore && o.Id > afterId)
            .OrderBy(o => o.Id)
            .Select(o => o.Id)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<List<Order>> ListAsync(CancellationToken ct)
    {
        return await context.Orders.ToListAsync(ct);
    }

    public async Task<List<Order>> ListWithItemAsync(CancellationToken ct)
    {
        return await context.Orders
            .Include(o => o.Items)
            .ToListAsync(ct);
    }
}
