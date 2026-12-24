using Vendora.Services.Inventory.Application.Abstractions.Persistence.Exceptions;

namespace Vendora.Services.Inventory.Application.InventoryItems;

public static class ReleaseStock
{
    public sealed record Command(IReadOnlyList<ItemDto> Items) : ICommand;

    public sealed record ItemDto(long ProductVariantId, int Quantity);

    public sealed class Handler(
        IInventoryItemRepository inventoryItemRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var inventoryItems = await inventoryItemRepository.ListAsync(
                productVariantIds: [.. cmd.Items.Select(i => i.ProductVariantId)],
                cancellationToken: cancellationToken);

            var dict = cmd.Items.ToDictionary(i => i.ProductVariantId);

            foreach (var variantId in dict.Keys.Except(inventoryItems.Select(i => i.ProductVariantId)))
                logger.LogWarning("Variant {VariantId} has no inventory item. Its stock was not released.", variantId);

            foreach (var inventoryItem in inventoryItems)
            {
                var releaseStockResult = inventoryItem.Release(
                    quantity: dict[inventoryItem.ProductVariantId].Quantity, 
                    occurredAt: utcNow);

                if (releaseStockResult.IsFailure)
                    return Result.Failure(releaseStockResult.Error);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
    }
}
