namespace Vendora.Services.Catalog.Infrastructure.Queries.Products;

public sealed class EfCoreListManagedProductsQueryService(ApplicationDbContext context, IConfiguration configuration)
    : ListManagedProducts.IQueryService
{
    public async Task<ListManagedProducts.Response> ExecuteAsync(
        ListManagedProducts.Query query,
        ListManagedProducts.ProductState? state,
        CancellationToken cancellationToken)
    {
        var baseUrl = (configuration["AzureBlobStorage:PublicBaseUrl"]
                       ?? throw new InvalidOperationException("Missing AzureBlobStorage:PublicBaseUrl configuration."))
            .Trim('/');

        var products = context.Products.AsNoTracking();

        products = state switch
        {
            null => products.Where(product => product.DeletedAt == null),
            ListManagedProducts.ProductState.Visible =>
                products.Where(product => product.DeletedAt == null && product.IsVisible),
            ListManagedProducts.ProductState.Hidden =>
                products.Where(product => product.DeletedAt == null && !product.IsVisible),
            ListManagedProducts.ProductState.Discontinued =>
                products.Where(product => product.DeletedAt == null && product.Status == ProductStatus.Discontinued),
            ListManagedProducts.ProductState.Deleted =>
                products.Where(product => product.DeletedAt != null),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown product state.")
        };

        if (query.CategoryId is not null)
            products = products.Where(product => product.CategoryId == query.CategoryId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            products = products.Where(product => product.Name.ToLower().Contains(term));
        }

        var count = await products.CountAsync(cancellationToken);

        // The ID breaks ties, so that a product is never on two pages.
        var rows = await products
            .OrderByDescending(product => product.CreatedAt)
            .ThenByDescending(product => product.Id)
            .Skip((query.Page - 1) * query.Size)
            .Take(query.Size)
            .Select(product => new
            {
                product.Id,
                product.Name,
                product.Brand,
                CategoryId = product.Category!.Id,
                CategoryName = product.Category.Name,
                MinPrice = product.Variants
                    .Where(variant => variant.DeletedAt == null)
                    .Min(variant => (decimal?)variant.Price) ?? 0m,
                MaxPrice = product.Variants
                    .Where(variant => variant.DeletedAt == null)
                    .Max(variant => (decimal?)variant.Price) ?? 0m,
                product.Currency,
                Image = product.Images
                    .OrderByDescending(image => image.IsPrimary)
                    .ThenBy(image => image.SortOrder)
                    .Select(image => new
                    {
                        ObjectKey = image.UseCutout ? image.CutoutObjectKey! : image.ObjectKey,
                        image.UseCutout
                    })
                    .FirstOrDefault(),
                VariantCount = product.Variants.Count(variant => variant.DeletedAt == null),
                product.Status,
                product.IsVisible,
                product.CreatedAt,
                product.UpdatedAt,
                product.DeletedAt
            })
            .ToListAsync(cancellationToken);

        return new ListManagedProducts.Response(
            query.Page,
            count,
            [
                .. rows.Select(row => new ListManagedProducts.ProductDto(
                    row.Id,
                    row.Name,
                    row.Brand,
                    new ListManagedProducts.CategoryDto(row.CategoryId, row.CategoryName),
                    row.MinPrice,
                    row.MaxPrice,
                    row.Currency,
                    row.Image is null ? null : $"{baseUrl}/{row.Image.ObjectKey.Trim('/')}",
                    row.Image?.UseCutout ?? false,
                    row.VariantCount,
                    row.Status.ToString(),
                    row.IsVisible,
                    row.CreatedAt,
                    row.UpdatedAt,
                    row.DeletedAt))
            ]);
    }
}
