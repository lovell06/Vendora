using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Identity.Domain.Users;

// Who receives a parcel and where. District is optional: Vietnam has had none since July 2025.
public sealed record AddressDetails
{
    public const int MaxRecipientNameLength = 256;
    public const int MaxPlaceNameLength = 128;
    public const int MaxStreetLength = 256;
    public const int MaxNoteLength = 512;

    public string RecipientName { get; private init; } = null!;
    public PhoneNumber PhoneNumber { get; private init; } = null!;
    public string Province { get; private init; } = null!;
    public string? District { get; private init; }
    public string Ward { get; private init; } = null!;
    public string Street { get; private init; } = null!;
    public string? Note { get; private init; }

    private AddressDetails()
    {
    }

    public static Result<AddressDetails> Create(
        string? recipientName,
        string? phoneNumber,
        string? province,
        string? district,
        string? ward,
        string? street,
        string? note)
    {
        recipientName = TrimToNull(recipientName);
        phoneNumber = TrimToNull(phoneNumber);
        province = TrimToNull(province);
        district = TrimToNull(district);
        ward = TrimToNull(ward);
        street = TrimToNull(street);
        note = TrimToNull(note);

        (string Name, string? Value)[] required =
        [
            ("recipientName", recipientName),
            ("phoneNumber", phoneNumber),
            ("province", province),
            ("ward", ward),
            ("street", street)
        ];

        var missing = required.Where(field => field.Value is null).Select(field => field.Name).ToList();

        if (missing.Count > 0)
            return Result<AddressDetails>.Failure(AddressErrors.RequiredFieldMissing(missing));

        (string Name, string? Value, int MaxLength)[] limited =
        [
            ("recipientName", recipientName, MaxRecipientNameLength),
            ("province", province, MaxPlaceNameLength),
            ("district", district, MaxPlaceNameLength),
            ("ward", ward, MaxPlaceNameLength),
            ("street", street, MaxStreetLength),
            ("note", note, MaxNoteLength)
        ];

        var tooLong = limited.Where(field => field.Value?.Length > field.MaxLength)
            .ToDictionary(field => field.Name, field => field.MaxLength);

        if (tooLong.Count > 0)
            return Result<AddressDetails>.Failure(AddressErrors.FieldTooLong(tooLong));

        if (!PhoneNumber.TryCreate(phoneNumber, out var validPhoneNumber))
            return Result<AddressDetails>.Failure(AddressErrors.PhoneNumberInvalid);

        return Result<AddressDetails>.Success(new AddressDetails
        {
            RecipientName = recipientName!,
            PhoneNumber = validPhoneNumber,
            Province = province!,
            District = district,
            Ward = ward!,
            Street = street!,
            Note = note
        });
    }

    private static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
