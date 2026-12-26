using Vendora.Web.Gateway.Admin;

namespace Vendora.Web.Features.Admin.Inventory;

/// <summary>A variant with its stock.</summary>
/// <param name="ProductName">Null when Catalog did not answer.</param>
/// <param name="Stock">Null while Inventory has not created the stock of a new variant yet.</param>
public sealed record StockRow(
    long VariantId, long ProductId, string Sku, string? ProductName, string? VariantName, InventoryItemDto? Stock)
{
    public ManagedProductImageDto? Image { get; init; }

    /// <summary>The variant or its product has been deleted. Its stock stays, because old orders can still refer to it.</summary>
    public bool IsDeleted { get; init; }

    /// <summary>Adds what only the product itself knows. The product is null until it has been loaded.</summary>
    public StockRow With(ManagedProductDto? product) =>
        product is null ? this : this with { Image = product.ImageOf(VariantId), IsDeleted = product.IsDeleted(VariantId) };
}
