using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Inventory.Domain.InventoryItems;

public class InventoryItem
{
    public long Id { get; init; }
    public required long ProductId { get; init; }
    public required long ProductVariantId { get; init; }
    public required string Sku { get; init; }
    public int OnHandQuantity { get; private set; }
    public int ReservedQuantity { get; private set; }
    public int AvailableQuantity => OnHandQuantity - ReservedQuantity;
    public bool IsAvailable => AvailableQuantity > 0;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    private readonly List<InventoryAdjustment> _adjustments = [];
    public IReadOnlyList<InventoryAdjustment> Adjustments => _adjustments;

    public uint Version { get; init; }

    private InventoryItem()
    {
    }

    public static Result<InventoryItem> Create(
        long productId,
        long productVariantId,
        string sku,
        DateTimeOffset createdAt)
    {
        if (productVariantId < 0)
            return Result<InventoryItem>.Failure(InventoryItemErrors.InvalidProductId);
        
        return Result<InventoryItem>.Success(new InventoryItem
        {
            Id = 0,
            ProductId = productId,
            ProductVariantId = productVariantId,
            Sku = sku,
            OnHandQuantity = 0,
            ReservedQuantity = 0,
            CreatedAt = createdAt
        });
    }

    public Result AdjustStock(InventoryAdjustment inventoryAdjustment, DateTimeOffset occurredAt)
    {
        // Added up as long, because the sum can be too large for an int.
        var onHandQuantity = (long)OnHandQuantity + inventoryAdjustment.QuantityChange;

        if (onHandQuantity < ReservedQuantity)
            return Result.Failure(InventoryItemErrors.InsufficientAvailableStock);

        if (onHandQuantity > int.MaxValue)
            return Result.Failure(InventoryItemErrors.QuantityTooLarge);

        OnHandQuantity = (int)onHandQuantity;
        UpdatedAt = occurredAt;
        _adjustments.Add(inventoryAdjustment);

        return Result.Success();
    }

    public Result Reserve(int quantity, DateTimeOffset occurredAt)
    {
        if (quantity <= 0)
            return Result.Failure(InventoryItemErrors.InvalidQuantity);
        
        if (quantity > AvailableQuantity)
            return Result.Failure(InventoryItemErrors.InsufficientAvailableStock);

        ReservedQuantity += quantity;
        UpdatedAt = occurredAt;

        return Result.Success();
    }

    public Result Release(int quantity, DateTimeOffset occurredAt)
    {
        if (quantity <= 0)
            return Result.Failure(InventoryItemErrors.InvalidQuantity);
        
        if (quantity > ReservedQuantity)
            return Result.Failure(InventoryItemErrors.InsufficientReservedStock);

        ReservedQuantity -= quantity;
        UpdatedAt = occurredAt;

        return Result.Success();
    }

    public Result Commit(int quantity, DateTimeOffset occurredAt)
    {
        if (quantity <= 0)
            return Result.Failure(InventoryItemErrors.InvalidQuantity);
        
        if (quantity > ReservedQuantity)
            return Result.Failure(InventoryItemErrors.InsufficientReservedStock);

        OnHandQuantity -= quantity;
        ReservedQuantity -= quantity;
        UpdatedAt = occurredAt;
        
        return Result.Success();
    }
}