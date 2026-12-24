namespace Vendora.Services.Catalog.Domain.Products;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(long id, CancellationToken cancellationToken);
    // Also loads the variants, removed ones included, with their images, and the images of the product.
    Task<Product?> GetWithDetailsAsync(long id, CancellationToken cancellationToken);
    void Add(Product product);
}