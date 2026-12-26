using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Application.Abstractions.Clients.Imaging;

public interface IImageBackgroundRemover
{
    // Returns the product alone, as a square WebP. Null when the background of the image is transparent already.
    // Fails with ErrorType.Unavailable when it cannot answer now. The image can still be used as it is.
    Task<Result<byte[]?>> RemoveAsync(ProductImageUpload image, CancellationToken cancellationToken);
}
