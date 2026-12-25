namespace Vendora.Services.Inventory.Application.InventoryItems;

public static class Paging
{
    public const int MaxSize = 100;

    public static readonly Error Invalid = Error.Validation(
        code: "inventory.invalid_paging",
        message: $"Page must be at least 1 and size must be from 1 to {MaxSize}.");

    // The product of both must fit in the int that the database query skips by.
    public static bool IsValid(int page, int size) =>
        page >= 1 && size is >= 1 and <= MaxSize && page <= int.MaxValue / size;
}
