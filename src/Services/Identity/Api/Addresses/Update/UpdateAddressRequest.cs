using Vendora.Services.Identity.Application.Addresses;

namespace Vendora.Services.Identity.Api.Addresses.Update;

public sealed class UpdateAddressRequest
{
    public const string Pattern = "/{id:guid}";

    // Not required here, so that all missing fields are reported together, by name.
    public string? RecipientName { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Province { get; init; }
    public string? District { get; init; }
    public string? Ward { get; init; }
    public string? Street { get; init; }
    public string? Note { get; init; }

    public UpdateAddress.Command ToCommand(Guid userId, Guid addressId)
    {
        return new UpdateAddress.Command(
            userId,
            addressId,
            RecipientName,
            PhoneNumber,
            Province,
            District,
            Ward,
            Street,
            Note);
    }
}
