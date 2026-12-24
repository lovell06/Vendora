using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Ordering.Infrastructure.Clients;

public sealed class HttpCartServiceClient(
    HttpClient client,
    ICurrentUser user) : ICartServiceClient
{
    public async Task<Result<SelectedItemsResponse>> GetSelectedItems(IReadOnlyList<long> productVariantIds, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/carts/items/query");
        message.Headers.Authorization = new AuthenticationHeaderValue(
            scheme: "bearer",
            parameter: await user.GetAccessTokenAsync());
        message.Content = JsonContent.Create(new { ProductVariantIds = productVariantIds });

        using var response = await client.SendAsync(message, ct);

        if (!response.IsSuccessStatusCode)
            return Result<SelectedItemsResponse>.Failure(await response.ReadErrorAsync(ct));

        var content = await response.Content.ReadFromJsonAsync<SelectedItemsResponse>(ct)
                           ?? throw new InvalidOperationException("Cannot convert JSON from HTTP Response.");

        return Result<SelectedItemsResponse>.Success(content);
    }
}