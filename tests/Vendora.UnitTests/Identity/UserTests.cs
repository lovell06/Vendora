using Vendora.BuildingBlocks.Results;
using Vendora.Services.Identity.Domain.Users;

namespace Vendora.UnitTests.Identity;

public sealed class UserTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(" ", "0901234567", "user_create_customer.full_name_empty")]
    [InlineData("Lan", " ", "user_create_customer.phone_number_empty")]
    [InlineData("Lan", "12345678", "user_create_customer.phone_number_invalid")]
    public void Create_rejects_a_missing_name_and_a_bad_phone_number(string fullName, string phoneNumber, string expectedCode)
    {
        var result = User.Create(Guid.NewGuid(), fullName, phoneNumber, CreatedAt);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedCode, result.Error.Code);
    }

    [Fact]
    public void Rename_trims_the_name()
    {
        var user = NewUser();

        Assert.True(user.Rename("  Lan Anh ", Now).IsSuccess);

        Assert.Equal("Lan Anh", user.FullName);
        Assert.Equal(Now, user.UpdatedAt);
    }

    [Theory]
    [InlineData(null, "user.full_name_empty")]
    [InlineData("  ", "user.full_name_empty")]
    [InlineData("257", "user.full_name_too_long")]
    public void Rename_rejects_an_empty_or_too_long_name(string? fullName, string expectedCode)
    {
        var user = NewUser();

        var result = user.Rename(fullName is "257" ? new string('a', 257) : fullName, Now);

        AssertRejected(result, expectedCode, "fullName");
        Assert.Equal("Lan", user.FullName);
        Assert.Null(user.UpdatedAt);
    }

    [Fact]
    public void ChangePhoneNumber_trims_the_number()
    {
        var user = NewUser();

        Assert.True(user.ChangePhoneNumber(" +84907654321 ", Now).IsSuccess);

        Assert.Equal("+84907654321", user.PhoneNumber.Value);
        Assert.Equal(Now, user.UpdatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345678")]
    public void ChangePhoneNumber_rejects_an_empty_or_bad_number(string? phoneNumber)
    {
        var user = NewUser();

        var result = user.ChangePhoneNumber(phoneNumber, Now);

        AssertRejected(result, "user.phone_number_invalid", "phoneNumber");
        Assert.Equal("0901234567", user.PhoneNumber.Value);
        Assert.Null(user.UpdatedAt);
    }

    private static User NewUser() => User.Create(Guid.NewGuid(), "Lan", "0901234567", CreatedAt).Value;

    private static void AssertRejected(Result result, string code, string field)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(code, result.Error.Code);
        Assert.Equal([field], result.Error.FieldErrors!.Keys);
    }
}
