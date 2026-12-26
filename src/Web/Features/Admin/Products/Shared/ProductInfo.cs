using Vendora.Web.Gateway.Admin;

namespace Vendora.Web.Features.Admin.Products.Shared;

/// <summary>The fields that a new product and an existing one share (see ProductInfoFields).</summary>
public sealed class ProductInfo
{
    public string Name { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Description { get; set; } = "";
    public int CategoryId { get; set; }

    public static ProductInfo From(ManagedProductDto product) => new()
    {
        Name = product.Name, Brand = product.Brand, Description = product.Description ?? "", CategoryId = product.Category.Id
    };

    /// <summary>A copy without spaces around the text, as it is sent to the server.</summary>
    public ProductInfo Trimmed() => new()
    {
        Name = Name.Trim(), Brand = Brand.Trim(), Description = Description.Trim(), CategoryId = CategoryId
    };

    public bool Matches(ManagedProductDto product) =>
        Name.Trim() == product.Name && Brand.Trim() == product.Brand && CategoryId == product.Category.Id
        && Description.Trim() == (product.Description ?? "").Trim();
}
