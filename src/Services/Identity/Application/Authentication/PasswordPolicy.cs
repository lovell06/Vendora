namespace Vendora.Services.Identity.Application.Authentication;

public static class PasswordPolicy
{
    public const int MinimumLength = 8;

    public static Result Validate(string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
            return Result.Failure(Error.Validation(
                code: "password_empty",
                message: "Password required."));

        if (password.Length < MinimumLength)
            return Result.Failure(Error.Validation(
                code: "password_too_short",
                message: $"Password must be at least {MinimumLength} characters."));

        return Result.Success();
    }
}
