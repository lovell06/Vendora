using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Ordering.Infrastructure.Clients;

public class HttpInventoryServiceClient(HttpClient client, ICurrentUser user) : IInventoryServiceClient
{
    public async Task<Result> ReserveAsync(IReadOnlyList<OrderItem> orderItems, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(
            method: HttpMethod.Post,
            requestUri: "/api/inventory-items/reserve");

        message.Headers.Authorization = new AuthenticationHeaderValue(
            scheme: "bearer",
            parameter: await user.GetAccessTokenAsync());
        
        message.Content = JsonContent.Create(new ReservedItemsDto
        {
            Items =
            [
                .. orderItems.Select(i => new ReservedItemDto
                {
                    ProductVariantId = i.VariantId,
                    Quantity = i.Quantity
                })
            ]
        });

        var response = await client.SendAsync(message, ct);

        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await response.ReadErrorAsync(ct));
    }
}

public struct ReservedItemDto
{
    public long ProductVariantId { get; init; }
    public int Quantity { get; init; }
}

public sealed class ReservedItemsDto
{
    public required IReadOnlyList<ReservedItemDto> Items { get; init; }
}