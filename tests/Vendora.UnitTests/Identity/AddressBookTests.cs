using Vendora.BuildingBlocks.Results;
using Vendora.Services.Identity.Domain.Users;

namespace Vendora.UnitTests.Identity;

public sealed class AddressBookTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 0, 0, 0, TimeSpan.Zero);
    private static readonly AddressDetails Details =
        AddressDetails.Create("Lan", "0901234567", "Hà Nội", null, "Phường Cửa Nam", "1 Tràng Thi", null).Value;

    private readonly User _user = User.Create(Guid.NewGuid(), "Lan", "0901234567", Now).Value;

    [Fact]
    public void Only_the_first_address_becomes_the_default_by_itself()
    {
        var first = Add(1);
        var second = Add(2);

        Assert.Equal((true, false), (first.IsDefault, second.IsDefault));
    }

    [Fact]
    public void Eleventh_address_is_refused_until_one_is_removed()
    {
        var first = Add(1);
        for (var i = 2; i <= 10; i++)
            Add(i);

        var refused = _user.AddAddress(Details, Now);

        Assert.Equal((ErrorType.Conflict, "address.limit_reached"), (refused.Error.Type, refused.Error.Code));

        _user.RemoveAddress(first.Id, Now);

        Assert.True(_user.AddAddress(Details, Now).IsSuccess);
    }

    [Fact]
    public void New_default_replaces_the_old_one()
    {
        var first = Add(1);
        var second = Add(2);

        Assert.True(_user.SetDefaultAddress(second.Id, Now).IsSuccess);

        Assert.Equal((false, true), (first.IsDefault, second.IsDefault));
    }

    [Fact]
    public void Newest_address_takes_over_when_the_default_one_is_removed()
    {
        var first = Add(1);
        var second = Add(2);
        var third = Add(3);

        Assert.True(_user.RemoveAddress(first.Id, Now).IsSuccess);
        Assert.Equal((false, false, true), (first.IsDefault, second.IsDefault, third.IsDefault));

        Assert.True(_user.RemoveAddress(second.Id, Now).IsSuccess);
        Assert.True(third.IsDefault);

        Assert.True(_user.RemoveAddress(third.Id, Now).IsSuccess);
        Assert.True(Add(4).IsDefault);
    }

    [Fact]
    public void Removed_and_unknown_addresses_are_not_found()
    {
        Add(1);
        var removed = Add(2);
        _user.RemoveAddress(removed.Id, Now);

        foreach (var id in new[] { removed.Id, Guid.NewGuid() })
        {
            Assert.Equal("address.not_found", _user.UpdateAddress(id, Details, Now).Error.Code);
            Assert.Equal("address.not_found", _user.SetDefaultAddress(id, Now).Error.Code);
            Assert.Equal("address.not_found", _user.RemoveAddress(id, Now).Error.Code);
        }
    }

    private UserAddress Add(int minute) => _user.AddAddress(Details, Now.AddMinutes(minute)).Value;
}
