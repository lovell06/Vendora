using Vendora.Services.Identity.Application.Addresses;

namespace Vendora.Services.Identity.Api.Addresses.Add;

public sealed class AddAddressRequest
{
    public const string Pattern = "";

    // Not required here, so that all missing fields are reported together, by name.
    public string? RecipientName { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Province { get; init; }
    public string? District { get; init; }
    public string? Ward { get; init; }
    public string? Street { get; init; }
    public string? Note { get; init; }

    public AddAddress.Command ToCommand(Guid userId)
    {
        return new AddAddress.Command(
            userId,
            RecipientName,
            PhoneNumber,
            Province,
            District,
            Ward,
            Street,
            Note);
    }
}
