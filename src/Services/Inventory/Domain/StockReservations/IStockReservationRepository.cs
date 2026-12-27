namespace Vendora.Services.Inventory.Domain.StockReservations;

public interface IStockReservationRepository
{
    Task<bool> TryInsertAsync(StockReservation reservation, CancellationToken cancellationToken);
    Task<StockReservation> GetForUpdateAsync(long orderId, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(long orderId, CancellationToken cancellationToken);
}
