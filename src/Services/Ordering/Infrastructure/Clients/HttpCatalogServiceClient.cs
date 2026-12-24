using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Ordering.Infrastructure.Clients;

public sealed class HttpCatalogServiceClient(
    HttpClient client) : ICatalogServiceClient
{
    public async Task<Result<ProductsInfoResponse>> GetProductVariantsInfoAsync(IReadOnlyList<long> productVariantIds, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/products/batch");
        message.Content = JsonContent.Create(new { ProductVariantIds = productVariantIds });

        using var response = await client.SendAsync(message, ct);

        if (!response.IsSuccessStatusCode)
            return Result<ProductsInfoResponse>.Failure(await response.ReadErrorAsync(ct));

        var content = await response.Content.ReadFromJsonAsync<ProductsInfoResponse>(ct);
        return content is null
            ? throw new InvalidOperationException("Cannot convert JSON from HTTP response.")
            : Result<ProductsInfoResponse>.Success(content);
    }
}