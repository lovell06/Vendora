namespace Vendora.Services.Catalog.Application.Abstractions.Clients.Inventory;

public interface IInventoryClient
{
    // Returns how many of each variant can still be sold. Zero when the variant has no inventory item yet.
    Task<Result<IReadOnlyDictionary<long, int>>> ListAvailabilityAsync(
        IReadOnlyCollection<long> productVariantIds, CancellationToken cancellationToken);
}
