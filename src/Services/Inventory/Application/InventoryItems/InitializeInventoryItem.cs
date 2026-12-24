namespace Vendora.Services.Inventory.Application.InventoryItems;

public static class InitializeInventoryItem
{
    public sealed record Command(long ProductId, long ProductVariantId, string Sku) : ICommand;

    public sealed class Handler(
        IInventoryItemRepository inventoryItemRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            if (await inventoryItemRepository.ExistsByProductVariantId(cmd.ProductVariantId, cancellationToken))
            {
                logger.LogInformation(
                    "Variant {VariantId} already has an inventory item. Nothing to do.", cmd.ProductVariantId);

                return Result.Success();
            }

            var result = InventoryItem.Create(
                productId: cmd.ProductId,
                productVariantId: cmd.ProductVariantId,
                sku: cmd.Sku,
                createdAt: utcNow);

            if (result.IsFailure)
            {
                return Result.Failure(result.Error);
            }

            inventoryItemRepository.Add(result.Value);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Inventory item created for variant {VariantId}.", cmd.ProductVariantId);

            return Result.Success();
        }
    }
}
