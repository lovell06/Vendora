namespace Vendora.Services.Ordering.Domain.Orders;

// A copy made when the order is placed. Later changes to the customer's address book do not reach it.
public sealed record ShippingAddress
{
    public const int MaxRecipientNameLength = 256;
    public const int MaxPhoneNumberLength = 20;
    public const int MaxPlaceNameLength = 128;
    public const int MaxStreetLength = 256;
    public const int MaxNoteLength = 512;

    public string RecipientName { get; private init; } = null!;
    public string PhoneNumber { get; private init; } = null!;
    public string Province { get; private init; } = null!;
    public string? District { get; private init; }
    public string Ward { get; private init; } = null!;
    public string Street { get; private init; } = null!;
    public string? Note { get; private init; }

    private ShippingAddress()
    {
    }

    // Identity checks each field when the customer saves the address, so one error for all of them is enough here.
    public static Result<ShippingAddress> Create(
        string? recipientName,
        string? phoneNumber,
        string? province,
        string? district,
        string? ward,
        string? street,
        string? note)
    {
        if (!IsValid(recipientName, MaxRecipientNameLength) ||
            !IsValid(phoneNumber, MaxPhoneNumberLength) ||
            !IsValid(province, MaxPlaceNameLength) ||
            !IsValid(ward, MaxPlaceNameLength) ||
            !IsValid(street, MaxStreetLength) ||
            district?.Length > MaxPlaceNameLength ||
            note?.Length > MaxNoteLength)
        {
            return Result<ShippingAddress>.Failure(OrderErrors.ShippingAddressInvalid);
        }

        return Result<ShippingAddress>.Success(new ShippingAddress
        {
            RecipientName = recipientName!,
            PhoneNumber = phoneNumber!,
            Province = province!,
            District = district,
            Ward = ward!,
            Street = street!,
            Note = note
        });
    }

    private static bool IsValid(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength;
}
