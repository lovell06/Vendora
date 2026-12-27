namespace Vendora.Services.Ordering.Application.Abstractions.Clients;

public interface IIdentityServiceClient
{
    // Finds only addresses of the signed-in customer.
    Task<Result<AddressDto>> GetAddressAsync(Guid addressId, CancellationToken ct);
}

public sealed class AddressDto
{
    public required string RecipientName { get; init; }
    public required string PhoneNumber { get; init; }
    public required string Province { get; init; }
    public string? District { get; init; }
    public required string Ward { get; init; }
    public required string Street { get; init; }
    public string? Note { get; init; }
}
