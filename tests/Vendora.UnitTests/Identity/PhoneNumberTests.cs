using Vendora.Services.Identity.Domain.Users;

namespace Vendora.UnitTests.Identity;

public sealed class PhoneNumberTests
{
    [Theory]
    [InlineData("123456789", "123456789")]
    [InlineData("123456789012345", "123456789012345")]
    [InlineData("+123456789012345", "+123456789012345")]
    [InlineData("  +84901234567 ", "+84901234567")]
    public void Nine_to_fifteen_digits_with_an_optional_plus_are_accepted(string raw, string expected)
    {
        Assert.True(PhoneNumber.TryCreate(raw, out var phoneNumber));
        Assert.Equal(expected, phoneNumber.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("12345678")]
    [InlineData("+12345678")]
    [InlineData("1234567890123456")]
    [InlineData("0901234abc")]
    [InlineData("0901+234567")]
    [InlineData("++84901234567")]
    [InlineData("0901 234 567")]
    [InlineData("٠٩٠١٢٣٤٥٦٧")]
    public void Anything_else_is_rejected(string? raw)
    {
        Assert.False(PhoneNumber.TryCreate(raw, out var phoneNumber));
        Assert.Null(phoneNumber);
    }
}
