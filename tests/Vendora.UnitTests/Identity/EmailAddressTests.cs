using Vendora.Services.Identity.Domain.Accounts;

namespace Vendora.UnitTests.Identity;

public sealed class EmailAddressTests
{
    [Theory]
    [InlineData("a@x.com")]
    [InlineData("A@X.com")]
    [InlineData("  a@x.COM ")]
    public void Create_normalizes_so_one_mailbox_has_one_value(string raw)
    {
        var result = EmailAddress.Create(raw);

        Assert.True(result.IsSuccess);
        Assert.Equal("a@x.com", result.Value.Value);
    }

    [Theory]
    [InlineData(null, "email_empty")]
    [InlineData("   ", "email_empty")]
    [InlineData("not-an-email", "email_invalid")]
    [InlineData("Someone <a@x.com>", "email_invalid")]
    public void Create_rejects_invalid_input(string? raw, string expectedCode)
    {
        var result = EmailAddress.Create(raw);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedCode, result.Error.Code);
    }
}
