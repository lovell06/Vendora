using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Catalog.Infrastructure.Clients;

public sealed class HttpInventoryClient(HttpClient client) : IInventoryClient
{
    public async Task<Result<CheckAvailabilityResult>> CheckAvailabilityAsync(long productVariantId, CancellationToken cancellationToken)
    {
        var response = await client.GetAsync(
            $"/api/inventory-items/{productVariantId}/availability",
            cancellationToken);
        
        if (!response.IsSuccessStatusCode)
            return Result<CheckAvailabilityResult>.Failure(await response.ReadErrorAsync(cancellationToken));

        var result = await response.Content.ReadFromJsonAsync<CheckAvailabilityResult>(cancellationToken);

        return result is null
            ? throw new InvalidOperationException("Has an error: \'Content from inventory is null\'")
            : Result<CheckAvailabilityResult>.Success(result);
    }
}