using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Identity.Domain.Users;

public static class AddressErrors
{
    // Also for an address of another user, so that nobody learns that it exists.
    public static readonly Error NotFound = Error.NotFound(
        code: "address.not_found",
        message: "Address is not found.");

    public static readonly Error LimitReached = Error.Conflict(
        code: "address.limit_reached",
        message: $"An address book holds at most {User.MaxAddresses} addresses.");

    public static readonly Error PhoneNumberInvalid = Invalid(
        code: "address.phone_number_invalid",
        message: UserErrors.PhoneNumberInvalid.Message,
        fieldErrors: new() { ["phoneNumber"] = [UserErrors.PhoneNumberInvalid.Message] });

    public static Error RequiredFieldMissing(IEnumerable<string> fields) => Invalid(
        code: "address.required_field_missing",
        message: "A required field is missing.",
        fieldErrors: fields.ToDictionary(field => field, _ => new[] { "This field is required." }));

    public static Error FieldTooLong(IReadOnlyDictionary<string, int> maxLengths) => Invalid(
        code: "address.field_too_long",
        message: "A field is too long.",
        fieldErrors: maxLengths.ToDictionary(field => field.Key, field => new[] { $"At most {field.Value} characters." }));

    private static Error Invalid(string code, string message, Dictionary<string, string[]> fieldErrors) => new()
    {
        Code = code,
        Message = message,
        Type = ErrorType.Validation,
        FieldErrors = fieldErrors
    };
}
