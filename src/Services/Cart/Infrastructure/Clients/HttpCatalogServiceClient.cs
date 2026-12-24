using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Cart.Infrastructure.Clients;

public sealed class HttpCatalogServiceClient(HttpClient client) : ICatalogServiceClient
{
    public async Task<Result<CatalogVariant>> GetVariantAsync(long productVariantId, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"/api/products/variants/{productVariantId}");
        using var response = await client.SendAsync(message, ct);

        if (!response.IsSuccessStatusCode)
            return Result<CatalogVariant>.Failure(await response.ReadErrorAsync(ct));

        var content = await response.Content.ReadFromJsonAsync<VariantResponse>(ct)
                      ?? throw new InvalidOperationException("Cannot convert JSON from HTTP response.");

        return Result<CatalogVariant>.Success(content.ProductVariant);
    }

    private sealed class VariantResponse
    {
        public required CatalogVariant ProductVariant { get; init; }
    }
}
