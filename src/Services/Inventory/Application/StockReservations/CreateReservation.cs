using Vendora.Services.Inventory.Domain.StockReservations;

namespace Vendora.Services.Inventory.Application.StockReservations;

public static class CreateReservation
{
    public sealed record Command(long OrderId, IReadOnlyList<ItemDto> Items) : ICommand;

    public readonly record struct ItemDto(long ProductVariantId, int Quantity);

    public static class Errors
    {
        public static readonly Error OrderIdInvalid = Error.Validation(
            code: "stock_reservation.order_id_invalid",
            message: "Order ID must be positive.");

        public static readonly Error ItemsEmpty = Error.Validation(
            code: "stock_reservation.items_empty",
            message: "At least one item is required.");

        public static readonly Error ItemsDiffer = Error.Conflict(
            code: "stock_reservation.items_differ",
            message: "The order already has a reservation with different items or quantities.");

        public static readonly Error Closed = Error.Conflict(
            code: "stock_reservation.closed",
            message: "The reservation for this order is closed.");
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

            if (cmd.OrderId <= 0)
                return Result.Failure(Errors.OrderIdInvalid);

            if (cmd.Items.Count == 0)
                return Result.Failure(Errors.ItemsEmpty);

            if (cmd.Items.Any(item => item.Quantity <= 0))
                return Result.Failure(InventoryItemErrors.InvalidQuantity);

            var quantities = new Dictionary<long, int>();
            foreach (var item in cmd.Items)
            {
                var total = (long)quantities.GetValueOrDefault(item.ProductVariantId) + item.Quantity;
                if (total > int.MaxValue)
                    return Result.Failure(InventoryItemErrors.InsufficientAvailableStock);

                quantities[item.ProductVariantId] = (int)total;
            }

            var now = clock.GetUtcNow();
            var reservation = StockReservation.Create(cmd.OrderId, quantities, now);
            if (!await reservations.TryInsertAsync(reservation, cancellationToken))
            {
                var existing = await reservations.GetForUpdateAsync(cmd.OrderId, cancellationToken);
                if (existing.Status != StockReservationStatus.Active)
                    return Result.Failure(Errors.Closed);

                if (!existing.HasSameItems(quantities))
                    return Result.Failure(Errors.ItemsDiffer);

                await transaction.CommitAsync(cancellationToken);
                return Result.Success();
            }

            var items = await inventory.ListForUpdateAsync([.. quantities.Keys], cancellationToken);
            if (items.Count != quantities.Count)
                return Result.Failure(InventoryItemErrors.InsufficientAvailableStock);

            foreach (var item in items)
            {
                var result = item.Reserve(quantities[item.ProductVariantId], now);
                if (result.IsFailure)
                    return result;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("Reserved stock for order {OrderId}.", cmd.OrderId);
            return Result.Success();
        }
    }
}
