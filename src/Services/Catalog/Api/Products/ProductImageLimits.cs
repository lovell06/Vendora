using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products;

public static class ProductImageLimits
{
    // Every image at its largest, plus 1 MB for the other form fields. Kestrel allows about 30 MB by default.
    // The Gateway has the same limit: MaxRequestBodySize of the route catalog-products.
    public const long MaxRequestBytes = ProductImageFiles.MaxCount * ProductImageFiles.MaxSizeBytes + 1024 * 1024;
}
