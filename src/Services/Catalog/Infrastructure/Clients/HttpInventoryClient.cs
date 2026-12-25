using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Catalog.Infrastructure.Clients;

public sealed class HttpInventoryClient(HttpClient client) : IInventoryClient
{
    // The most that Inventory accepts in one request.
    private const int MaxVariantsPerRequest = 100;

    public async Task<Result<IReadOnlyDictionary<long, int>>> ListAvailabilityAsync(
        IReadOnlyCollection<long> productVariantIds, CancellationToken cancellationToken)
    {
        var quantities = new Dictionary<long, int>(productVariantIds.Count);

        foreach (var ids in productVariantIds.Chunk(MaxVariantsPerRequest))
        {
            using var response = await client.PostAsJsonAsync(
                "/internal/availability",
                new { ProductVariantIds = ids },
                cancellationToken);

            if (!response.IsSuccessStatusCode)
                return Result<IReadOnlyDictionary<long, int>>.Failure(await response.ReadErrorAsync(cancellationToken));

            var content = await response.Content.ReadFromJsonAsync<AvailabilityResponse>(cancellationToken)
                          ?? throw new InvalidOperationException("Cannot convert JSON from HTTP response.");

            foreach (var variant in content.Variants)
                quantities[variant.ProductVariantId] = variant.AvailableQuantity;
        }

        return Result<IReadOnlyDictionary<long, int>>.Success(quantities);
    }

    // Required, so that a response without these fields fails instead of reading as out of stock.
    private sealed class AvailabilityResponse
    {
        public required IReadOnlyList<VariantAvailability> Variants { get; init; }
    }

    private sealed class VariantAvailability
    {
        public required long ProductVariantId { get; init; }
        public required int AvailableQuantity { get; init; }
    }
}
