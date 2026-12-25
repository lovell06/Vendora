using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Inventory.Domain.InventoryItems;

public static class InventoryAdjustmentErrors
{
    public static readonly Error ReasonRequired = Error.Validation(
        code: "inventory_adjustment.reason_required",
        message: "A reason is required.");

    public static readonly Error ReasonTooLong = Error.Validation(
        code: "inventory_adjustment.reason_too_long",
        message: $"The reason must be at most {InventoryAdjustment.MaxReasonLength} characters.");
}
