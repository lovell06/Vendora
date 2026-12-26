namespace Vendora.Web.Gateway.Admin;

// ---- Products ----

public sealed record ManagedProductSummaryDto(
    long Id, string Name, string Brand, CategoryDto Category, decimal MinPrice, decimal MaxPrice, string Currency,
    string? ImageUrl, bool ImageIsCutout, int VariantCount, string Status, bool IsVisible, DateTimeOffset? DeletedAt);

public sealed record ManagedProductListDto(int Page, int TotalCount, IReadOnlyList<ManagedProductSummaryDto> Products);

public sealed record ManagedVariantDto(
    long Id, string Sku, string Name, decimal Price, DateTimeOffset? DeletedAt, IReadOnlyList<long> ImageIds,
    bool InStock, int AvailableQuantity);

public sealed record ManagedProductImageDto(
    long Id, string Url, int SortOrder, bool IsCutout, string OriginalUrl, string? CutoutUrl)
{
    // A transparent original can have both URLs before the admin changes its display in the store.
    public bool ShowAsCutout => IsCutout || CutoutUrl == OriginalUrl;
}

public sealed record ManagedProductDto(
    long Id, string Name, string? Description, string Brand, CategoryDto Category, string Currency,
    string Status, bool IsVisible, DateTimeOffset? DeletedAt,
    IReadOnlyList<ManagedVariantDto> Variants, IReadOnlyList<ManagedProductImageDto> Images)
{
    // Removed variants stay in the answer because orders and stock still refer to them.
    public IEnumerable<ManagedVariantDto> ActiveVariants => Variants.Where(variant => variant.DeletedAt is null);

    public bool IsDeleted(long variantId) => DeletedAt is not null || Variants.Any(variant => variant.Id == variantId && variant.DeletedAt is not null);

    public ManagedProductImageDto? ImageOf(long variantId)
    {
        var ids = Variants.FirstOrDefault(variant => variant.Id == variantId)?.ImageIds ?? [];
        return Images.FirstOrDefault(image => ids.Contains(image.Id)) ?? Images.FirstOrDefault();
    }
}

public sealed record ManagedProductResponse(ManagedProductDto Product);

public sealed record ProductVariantInput(string Sku, string Name, decimal Price, IReadOnlyList<int> ImageIndexes);

public sealed record ProductImageFile(
    string FileName, string ContentType, Func<Stream> OpenRead, byte[]? Cutout = null, bool UseCutout = false);

public sealed record AddedImagesDto(IReadOnlyList<long> ImageIds);

public sealed record CreateProductInput(
    string Name, string? Description, string Brand, int CategoryId, bool IsVisible,
    IReadOnlyList<ProductVariantInput> Variants, IReadOnlyList<ProductImageFile> Images);

public sealed record CreatedProductDto(long Id);

// ---- Stock ----

public sealed record InventoryItemDto(
    long Id, long ProductId, long ProductVariantId, string Sku,
    int OnHandQuantity, int ReservedQuantity, int AvailableQuantity);

public sealed record InventoryListDto(int Page, int TotalCount, IReadOnlyList<InventoryItemDto> InventoryItems);

// CreatedBy is an account ID, and null when the system made the change.
public sealed record StockAdjustmentDto(
    Guid Id, int QuantityChange, string Type, string Reason, Guid? CreatedBy, long? OrderId, DateTimeOffset CreatedAt);

public sealed record StockAdjustmentListDto(int Page, int TotalCount, IReadOnlyList<StockAdjustmentDto> Adjustments);
