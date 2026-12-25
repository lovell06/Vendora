namespace Vendora.Services.Inventory.Application.InventoryItems;

public static class AdjustInventoryItem
{
    public sealed record Command(
        long InventoryItemId,
        int QuantityChange,
        string? Reason,
        Guid CreatedBy) : ICommand;

    public sealed class Handler(
        IInventoryItemRepository inventoryItemRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var inventoryItem = await inventoryItemRepository.GetAsync(cmd.InventoryItemId, cancellationToken);

            if (inventoryItem is null)
            {
                return Result.Failure(new Error
                {
                    Code = "inventory_items_adjustment.not_found",
                    Message = "Product is not found.",
                    Type = ErrorType.NotFound
                });
            }

            var createdAdjustmentResult = InventoryAdjustment.Create(
                inventoryItemId: cmd.InventoryItemId,
                quantityChange: cmd.QuantityChange,
                reason: cmd.Reason,
                createdBy: cmd.CreatedBy,
                createdAt: utcNow);

            if (createdAdjustmentResult.IsFailure)
            {
                return Result.Failure(createdAdjustmentResult.Error);
            }

            var adjustmentResult = inventoryItem.AdjustStock(createdAdjustmentResult.Value, utcNow);
            if (adjustmentResult.IsFailure)
            {
                return Result.Failure(adjustmentResult.Error);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "Stock of inventory item {InventoryItemId} changed by {QuantityChange} by user {UserId}.",
                cmd.InventoryItemId, cmd.QuantityChange, cmd.CreatedBy);

            return Result.Success();
        }
    }
}
