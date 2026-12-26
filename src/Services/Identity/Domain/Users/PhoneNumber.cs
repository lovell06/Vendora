using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Vendora.Services.Identity.Domain.Users;

public sealed partial record PhoneNumber
{
    public string Value { get; }

    private PhoneNumber(string value)
    {
        Value = value;
    }

    // No error here: every API that takes a phone number has its own error code for a bad one.
    public static bool TryCreate(string? raw, [NotNullWhen(true)] out PhoneNumber? phoneNumber)
    {
        var value = raw?.Trim();

        phoneNumber = value is not null && Format().IsMatch(value) ? new PhoneNumber(value) : null;

        return phoneNumber is not null;
    }

    // Only for values read back from the database. Numbers saved before the format was checked can still be read.
    public static PhoneNumber FromTrusted(string value) => new(value);

    public override string ToString() => Value;

    [GeneratedRegex("^\\+?[0-9]{9,15}$")]
    private static partial Regex Format();
}
