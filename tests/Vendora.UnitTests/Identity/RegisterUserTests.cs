using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Identity.Application.Abstractions.Authentication;
using Vendora.Services.Identity.Application.Abstractions.Persistence;
using Vendora.Services.Identity.Application.Authentication;
using Vendora.Services.Identity.Domain.Accounts;
using Vendora.Services.Identity.Domain.Users;

namespace Vendora.UnitTests.Identity;

public sealed class RegisterUserTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IPasswordHashProvider _hasher = Substitute.For<IPasswordHashProvider>();

    public RegisterUserTests() => _hasher.Hash(Arg.Any<string>()).Returns("hash");

    [Fact]
    public async Task Phone_number_is_saved_without_the_spaces_around_it()
    {
        var result = await RegisterAsync(" 0901234567 ");

        Assert.True(result.IsSuccess);
        _users.Received(1).Add(Arg.Is<User>(user => user.PhoneNumber.Value == "0901234567"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(" ", "phone_number_empty")]
    [InlineData("0901 234 567", "phone_number_invalid")]
    public async Task Bad_phone_number_is_rejected(string phoneNumber, string expectedCode)
    {
        var result = await RegisterAsync(phoneNumber);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(expectedCode, result.Error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private Task<Result> RegisterAsync(string phoneNumber)
    {
        var handler = new RegisterUser.Handler(
            Substitute.For<IAccountRepository>(), _users, Substitute.For<IIntegrationEventOutbox>(), _unitOfWork, _hasher,
            NullLogger<RegisterUser.Handler>.Instance, TimeProvider.System);

        return handler.Handle(new("lan@mail.com", "Password123", "Lan", phoneNumber), TestContext.Current.CancellationToken);
    }
}
