namespace Vendora.Services.Cart.Application.Abstractions.Clients;

public interface ICatalogServiceClient
{
    Task<Result<CatalogVariant>> GetVariantAsync(long productVariantId, CancellationToken ct);
}

public sealed class CatalogVariant
{
    // Required, so that a response without it fails instead of reading as "not purchasable".
    public required bool IsPurchasable { get; init; }
}
