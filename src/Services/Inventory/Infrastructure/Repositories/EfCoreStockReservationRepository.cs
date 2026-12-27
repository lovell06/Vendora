namespace Vendora.Services.Inventory.Infrastructure.Repositories;

public sealed class EfCoreStockReservationRepository(ApplicationDbContext context) : IStockReservationRepository
{
    public async Task<bool> TryInsertAsync(StockReservation reservation, CancellationToken cancellationToken)
    {
        var inserted = await context.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO stock_reservations (order_id, status, created_at)
             VALUES ({reservation.OrderId}, {reservation.Status.ToString()}, {reservation.CreatedAt})
             ON CONFLICT (order_id) DO NOTHING
             """, cancellationToken);

        if (inserted == 0)
            return false;

        context.Set<StockReservationItem>().AddRange(reservation.Items);
        return true;
    }

    public Task<StockReservation> GetForUpdateAsync(long orderId, CancellationToken cancellationToken)
    {
        return context.StockReservations
            .FromSql($"""
                SELECT *, xmin
                FROM stock_reservations
                WHERE order_id = {orderId}
                FOR UPDATE
                """)
            .Include(reservation => reservation.Items)
            .SingleAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(long orderId, CancellationToken cancellationToken) =>
        context.StockReservations.AnyAsync(reservation => reservation.OrderId == orderId, cancellationToken);
}
