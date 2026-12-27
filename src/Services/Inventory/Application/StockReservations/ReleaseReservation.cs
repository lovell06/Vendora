using Vendora.Services.Inventory.Domain.StockReservations;

namespace Vendora.Services.Inventory.Application.StockReservations;

public static class ReleaseReservation
{
    public sealed record Command(long OrderId) : ICommand;

    public static class Errors
    {
        public static readonly Error InventoryItemMissing = Error.Unexpected(
            code: "stock_reservation.inventory_item_missing",
            message: "A reserved variant has no inventory item.");
    }

    public sealed class Handler(
        IStockReservationRepository reservations,
        IInventoryItemRepository inventory,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

            // A release can arrive before the request to reserve stock.
            var released = StockReservation.CreateReleased(cmd.OrderId, clock.GetUtcNow());
            if (await reservations.TryInsertAsync(released, cancellationToken))
            {
                await transaction.CommitAsync(cancellationToken);
                logger.LogInformation("Recorded an early release for order {OrderId}.", cmd.OrderId);
                return Result.Success();
            }

            var reservation = await reservations.GetForUpdateAsync(cmd.OrderId, cancellationToken);
            var now = clock.GetUtcNow();
            if (!reservation.TryRelease(now))
            {
                if (reservation.Status is StockReservationStatus.Committed or StockReservationStatus.Returned)
                    logger.LogError(
                        "Cannot release {Status} reservation for order {OrderId}.", reservation.Status, cmd.OrderId);

                await transaction.CommitAsync(cancellationToken);
                return Result.Success();
            }

            var quantities = reservation.Items.ToDictionary(item => item.ProductVariantId, item => item.Quantity);
            var items = await inventory.ListForUpdateAsync([.. quantities.Keys], cancellationToken);
            if (items.Count != quantities.Count)
                return Result.Failure(Errors.InventoryItemMissing);

            foreach (var item in items)
            {
                var result = item.Release(quantities[item.ProductVariantId], now);
                if (result.IsFailure)
                    return result;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("Released stock for order {OrderId}.", cmd.OrderId);
            return Result.Success();
        }
    }
}
