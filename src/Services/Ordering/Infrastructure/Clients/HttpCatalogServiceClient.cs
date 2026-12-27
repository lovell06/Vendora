namespace Vendora.Services.Ordering.Infrastructure.Clients;

public sealed class HttpCatalogServiceClient(
    HttpClient client) : ICatalogServiceClient
{
    public async Task<Result<ProductsInfoResponse>> GetProductVariantsInfoAsync(IReadOnlyList<long> productVariantIds, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/products/batch");
        message.Content = JsonContent.Create(new { ProductVariantIds = productVariantIds });

        return await client.SendForJsonAsync<ProductsInfoResponse>(message, "Catalog", ct);
    }
}
