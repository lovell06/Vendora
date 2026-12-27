namespace Vendora.Services.Identity.Application.Addresses;

public sealed record AddressDto(
    Guid Id,
    string RecipientName,
    string PhoneNumber,
    string Province,
    string? District,
    string Ward,
    string Street,
    string? Note,
    bool IsDefault);
