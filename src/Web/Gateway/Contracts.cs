namespace Vendora.Web.Gateway;

// Response shapes of the backend APIs, as exposed through the API Gateway.

public sealed record CategoryDto(int Id, string Name);

public sealed record CategoryListDto(int Page, int TotalCount, IReadOnlyList<CategoryDto> Categories);

// InStock is null when Inventory did not answer, so "unknown" is not shown as "out of stock".
public sealed record ProductSummaryDto(
    long Id, string Name, decimal MinPrice, decimal MaxPrice, string Currency, string? ImageUrl, bool ImageIsCutout,
    int CategoryId, bool? InStock);

public sealed record ProductListDto(
    CategoryDto? Category, int Page, int TotalCount, IReadOnlyList<ProductSummaryDto> Products);

public sealed record ProductImageDto(long Id, string Url, int SortOrder, bool IsCutout);

public sealed record ProductVariantDto(
    long Id, string Sku, string Name, decimal Price, IReadOnlyList<long> ImageIds,
    bool InStock, int AvailableQuantity);

public sealed record ProductDetailDto(
    long Id, string Name, string? Description, string Brand, CategoryDto Category,
    string Currency, string Status,
    IReadOnlyList<ProductVariantDto> Variants, IReadOnlyList<ProductImageDto> Images)
{
    /// <summary>Customers can still look at the product but not buy it.</summary>
    public bool IsDiscontinued => Status == "Discontinued";

    /// <summary>The first photo of the variant, or the main photo of the product when the variant has none.</summary>
    public ProductImageDto? ImageOf(ProductVariantDto? variant) =>
        SortedImages.FirstOrDefault(image => variant?.ImageIds.Contains(image.Id) == true) ?? SortedImages.FirstOrDefault();

    // The API does not promise an order.
    public IEnumerable<ProductImageDto> SortedImages => Images.OrderBy(image => image.SortOrder);
}

public sealed record ProductDetailResponse(ProductDetailDto Product);

// IsPurchasable is false when the variant or its product is hidden, discontinued or deleted. It does not look at the stock.
public sealed record VariantLookupDto(
    long ProductId, long VariantId, string ProductName, string VariantName,
    string Sku, decimal Price, string Currency, bool IsPurchasable);

public sealed record VariantLookupResponse(IReadOnlyList<VariantLookupDto> ProductVariants);

public sealed record CartItemDto(long ProductVariantId, int Quantity);

public sealed record CartResponse(IReadOnlyList<CartItemDto> Items);

public sealed record RefreshTokenDto(Guid Id, string Value);

public sealed record LoginResponse(Guid UserId, string AccessToken, RefreshTokenDto RefreshToken);

public sealed record ProfileDto(string Email, string Role, string FullName, string PhoneNumber);

// District is for addresses from before July 2025, when Vietnam still had districts.
public sealed record AddressDto(
    Guid Id, string RecipientName, string PhoneNumber, string Province, string? District, string Ward, string Street,
    string? Note, bool IsDefault);

/// <summary>The default address comes first.</summary>
public sealed record AddressListDto(IReadOnlyList<AddressDto> Addresses)
{
    /// <summary>The server refuses to add more.</summary>
    public const int MaxCount = 10;
}

public sealed record AddressInput(
    string RecipientName, string PhoneNumber, string Province, string? District, string Ward, string Street, string? Note);

public sealed record CreatedAddressDto(Guid Id);
