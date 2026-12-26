using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products;

public static class ProductImageLimits
{
    // Room for the other form fields.
    private const long FormBytes = 1024 * 1024;

    // Every image and its cutout at their largest. Kestrel allows about 30 MB by default.
    // The Gateway has the same limit: MaxRequestBodySize of the route catalog-products.
    public const long MaxRequestBytes =
        ProductImageFiles.MaxCount * (ProductImageFiles.MaxSizeBytes + ProductImageFiles.MaxCutoutSizeBytes) + FormBytes;

    // For the requests that take one image.
    public const long MaxSingleImageRequestBytes = ProductImageFiles.MaxSizeBytes + FormBytes;
}
