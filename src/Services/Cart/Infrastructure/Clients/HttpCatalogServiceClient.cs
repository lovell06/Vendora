using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Cart.Infrastructure.Clients;

public sealed class HttpCatalogServiceClient(HttpClient client) : ICatalogServiceClient
{
    public async Task<Result> ProductExistsByIdAsync(long productVariantId, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"/api/products/variants/{productVariantId}");
        var response = await client.SendAsync(message, ct);

        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await response.ReadErrorAsync(ct));
    }
}
