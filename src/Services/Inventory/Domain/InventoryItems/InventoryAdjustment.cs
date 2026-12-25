using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Inventory.Domain.InventoryItems;

public sealed class InventoryAdjustment
{
    public const int MaxReasonLength = 256;

    public Guid Id { get; init; }
    public long InventoryItemId { get; init; }
    public int QuantityChange { get; init; }
    public required string Reason { get; init; }
    public InventoryAdjustmentType Type { get; init; }

    // Only set for Shipment and Return.
    public long? OrderId { get; init; }

    // Null when the system made the change.
    public Guid? CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    private InventoryAdjustment()
    {
    }

    // A change made by hand.
    public static Result<InventoryAdjustment> Create(
        long inventoryItemId,
        int quantityChange,
        string? reason,
        Guid createdBy,
        DateTimeOffset createdAt)
    {
        if (inventoryItemId < 0)
        {
            return Result<InventoryAdjustment>.Failure(new Error
            {
                Code = "inventory_adjustment.inventory_item_id_invalid",
                Message = "Inventory item ID invalid.",
                Type = ErrorType.Validation
            });
        }

        if (quantityChange == 0)
            return Result<InventoryAdjustment>.Failure(InventoryItemErrors.QuantityChangeCannotBeZero);

        reason = reason?.Trim();

        if (string.IsNullOrEmpty(reason))
            return Result<InventoryAdjustment>.Failure(InventoryAdjustmentErrors.ReasonRequired);

        if (reason.Length > MaxReasonLength)
            return Result<InventoryAdjustment>.Failure(InventoryAdjustmentErrors.ReasonTooLong);

        return Result<InventoryAdjustment>.Success(new InventoryAdjustment
        {
            Id = Guid.CreateVersion7(),
            InventoryItemId = inventoryItemId,
            QuantityChange = quantityChange,
            Reason = reason,
            Type = InventoryAdjustmentType.Manual,
            CreatedBy = createdBy,
            CreatedAt = createdAt
        });
    }
}