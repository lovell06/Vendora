using Vendora.Web.Gateway;

namespace Vendora.UnitTests.Web;

public sealed class PhoneFormatterTests
{
    [Theory]
    [InlineData("0901 234 567", "0901234567")]
    [InlineData(" 0901.234-567 ", "0901234567")]
    [InlineData("+84 901 234 567", "+84901234567")]
    [InlineData("0901 23", null)]
    [InlineData("0901 234 56a", null)]
    [InlineData(null, null)]
    public void Reads_a_number_written_in_groups(string? text, string? expected) =>
        Assert.Equal(expected, PhoneFormatter.Parse(text));

    [Theory]
    [InlineData("0901234567", "0901 234 567")]
    [InlineData("+84901234567", "+84901234567")]
    public void Shows_a_mobile_number_in_groups(string number, string expected) =>
        Assert.Equal(expected, PhoneFormatter.Format(number));
}
