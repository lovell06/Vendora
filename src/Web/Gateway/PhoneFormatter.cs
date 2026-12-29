using System.Text.RegularExpressions;

namespace Vendora.Web.Gateway;

/// <summary>People write phone numbers in groups; the API only takes digits.</summary>
public static partial class PhoneFormatter
{
    /// <summary>A Vietnamese mobile number in groups, such as "0901 234 567". Other numbers stay as they are.</summary>
    public static string Format(string number) =>
        MobileNumber().IsMatch(number) ? $"{number[..4]} {number[4..7]} {number[7..]}" : number;

    /// <summary>The number as the API takes it, or null when it is not a phone number.</summary>
    public static string? Parse(string? text)
    {
        var number = Separators().Replace(text ?? "", "");
        return Valid().IsMatch(number) ? number : null;
    }

    [GeneratedRegex("^0[0-9]{9}$")]
    private static partial Regex MobileNumber();

    [GeneratedRegex(@"[\s.\-]")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^\+?[0-9]{9,15}$")]
    private static partial Regex Valid();
}
