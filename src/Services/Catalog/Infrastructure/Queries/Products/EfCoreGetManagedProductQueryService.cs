namespace Vendora.Services.Catalog.Infrastructure.Queries.Products;

public sealed class EfCoreGetManagedProductQueryService(ApplicationDbContext context, IConfiguration configuration)
    : GetManagedProduct.IQueryService
{
    public async Task<GetManagedProduct.ProductDto?> ExecuteAsync(
        GetManagedProduct.Query query, CancellationToken cancellationToken)
    {
        var baseUrl = (configuration["AzureBlobStorage:PublicBaseUrl"]
                       ?? throw new InvalidOperationException("Missing AzureBlobStorage:PublicBaseUrl configuration."))
            .Trim('/');

        return await context.Products
            .AsNoTracking()
            .AsSplitQuery()
            .Where(product => product.Id == query.Id)
            .Select(product => new GetManagedProduct.ProductDto(
                product.Id,
                product.Name,
                product.Description,
                product.Brand,
                new GetManagedProduct.CategoryDto(product.Category!.Id, product.Category.Name),
                product.Currency,
                product.Status.ToString(),
                product.IsVisible,
                product.CreatedAt,
                product.UpdatedAt,
                product.DeletedAt,
                product.Variants
                    .OrderBy(variant => variant.Id)
                    .Select(variant => new GetManagedProduct.ProductVariantDto(
                        variant.Id,
                        variant.Sku,
                        variant.Name,
                        variant.Price,
                        variant.DeletedAt,
                        variant.ImageAssignments.Select(image => image.ProductImageId).ToList(),
                        false,
                        0))
                    .ToList(),
                product.Images
                    .OrderBy(image => image.SortOrder)
                    .Select(image => new GetManagedProduct.ProductImageDto(
                        image.Id,
                        $"{baseUrl}/{(image.UseCutout ? image.CutoutObjectKey! : image.ObjectKey).Trim('/')}",
                        image.SortOrder,
                        image.UseCutout,
                        $"{baseUrl}/{image.ObjectKey.Trim('/')}",
                        image.CutoutObjectKey == null ? null : $"{baseUrl}/{image.CutoutObjectKey.Trim('/')}"))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
