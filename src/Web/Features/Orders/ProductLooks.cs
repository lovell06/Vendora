using Vendora.Web.Components.UI.Shapes;
using Vendora.Web.Gateway;

namespace Vendora.Web.Features.Orders;

/// <summary>
/// Photos for the products of an order, which the Ordering API does not return. They are kept for the circuit.
/// A product that is hidden or deleted by now has no photo.
/// </summary>
public sealed class ProductLooks(GatewayClient gateway)
{
    private readonly Dictionary<long, ProductDetailDto> _products = [];

    public async Task LoadAsync(IEnumerable<long> productIds)
    {
        var missing = productIds.Distinct().Where(id => !_products.ContainsKey(id)).ToList();
        foreach (var result in await Task.WhenAll(missing.Select(id => gateway.GetProductAsync(id))))
            if (result is { Ok: true, Value: { } product }) _products[product.Id] = product;
    }

    public ProductImageDto? ImageOf(long productId, long variantId) =>
        _products.TryGetValue(productId, out var product)
            ? product.ImageOf(product.Variants.FirstOrDefault(variant => variant.Id == variantId))
            : null;

    public CategoryStyle StyleOf(long productId) =>
        _products.TryGetValue(productId, out var product) ? CategoryStyle.For(product.Category.Id) : CategoryStyle.All;
}
