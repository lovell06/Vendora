using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Identity.Domain.Users;

public static class UserErrors
{
    public static readonly Error NotFound = Error.NotFound(
        code: "user.not_found",
        message: "User is not found.");

    public static readonly Error FullNameEmpty = Invalid(
        code: "user.full_name_empty",
        field: "fullName",
        message: "Full name is required.");

    public static readonly Error FullNameTooLong = Invalid(
        code: "user.full_name_too_long",
        field: "fullName",
        message: $"Full name must be at most {User.MaxFullNameLength} characters.");

    public static readonly Error PhoneNumberInvalid = Invalid(
        code: "user.phone_number_invalid",
        field: "phoneNumber",
        message: "Phone number must have 9 to 15 digits and may start with a plus sign.");

    private static Error Invalid(string code, string field, string message) => new()
    {
        Code = code,
        Message = message,
        Type = ErrorType.Validation,
        FieldErrors = new Dictionary<string, string[]> { [field] = [message] }
    };
}
