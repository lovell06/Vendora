using Vendora.BuildingBlocks.Results;
using Vendora.Services.Identity.Domain.Users;

namespace Vendora.UnitTests.Identity;

public sealed class AddressDetailsTests
{
    [Fact]
    public void Text_is_trimmed_and_empty_optional_fields_become_null()
    {
        var details = Create(recipientName: " Lan ", phoneNumber: " 0901234567 ", district: " ", note: "").Value;

        Assert.Equal("Lan", details.RecipientName);
        Assert.Equal("0901234567", details.PhoneNumber.Value);
        Assert.Null(details.District);
        Assert.Null(details.Note);
    }

    [Fact]
    public void All_missing_fields_are_named()
    {
        var result = AddressDetails.Create(null, " ", "", null, null, "  ", null);

        AssertRejected(result, "address.required_field_missing", "recipientName", "phoneNumber", "province", "ward", "street");
    }

    [Fact]
    public void All_fields_that_are_too_long_are_named()
    {
        Assert.True(Create(province: new('a', 128), note: new('a', 512)).IsSuccess);

        var result = Create(province: new('a', 129), note: new('a', 513));

        AssertRejected(result, "address.field_too_long", "province", "note");
    }

    [Fact]
    public void Bad_phone_number_is_rejected()
    {
        AssertRejected(Create(phoneNumber: "12345678"), "address.phone_number_invalid", "phoneNumber");
    }

    private static Result<AddressDetails> Create(
        string recipientName = "Lan",
        string phoneNumber = "0901234567",
        string province = "Hà Nội",
        string? district = null,
        string? note = null) =>
        AddressDetails.Create(recipientName, phoneNumber, province, district, "Phường Cửa Nam", "1 Tràng Thi", note);

    private static void AssertRejected(Result<AddressDetails> result, string code, params string[] fields)
    {
        Assert.True(result.IsFailure);
        Assert.Equal((ErrorType.Validation, code), (result.Error.Type, result.Error.Code));
        Assert.Equal(fields, result.Error.FieldErrors!.Keys);
    }
}
