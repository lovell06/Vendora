using System.Net.Mail;
using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Identity.Domain.Accounts;

public sealed record EmailAddress
{
    public const int MaxLength = 256;

    public string Value { get; }

    private EmailAddress(string value)
    {
        Value = value;
    }

    public static Result<EmailAddress> Create(string? raw)
    {
        var value = raw?.Trim().ToLowerInvariant();

        if (string.IsNullOrEmpty(value))
            return Result<EmailAddress>.Failure(Error.Validation(
                code: "email_empty",
                message: "Email required."));

        if (value.Length > MaxLength
            || !MailAddress.TryCreate(value, out var parsed)
            || parsed.Address != value)
            return Result<EmailAddress>.Failure(Error.Validation(
                code: "email_invalid",
                message: "Email is invalid."));

        return Result<EmailAddress>.Success(new EmailAddress(value));
    }

    // Only for values read back from the database, which were validated when written.
    public static EmailAddress FromTrusted(string value) => new(value);

    public override string ToString() => Value;
}
