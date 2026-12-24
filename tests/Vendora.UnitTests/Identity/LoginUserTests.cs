using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Identity.Application.Abstractions.Authentication;
using Vendora.Services.Identity.Application.Authentication;
using Vendora.Services.Identity.Domain.Accounts;

namespace Vendora.UnitTests.Identity;

public sealed class LoginUserTests
{
    private const string Password = "correct-password";
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);

    private readonly IAccountRepository _accounts = Substitute.For<IAccountRepository>();
    private readonly IPasswordHashProvider _hasher = Substitute.For<IPasswordHashProvider>();
    private readonly IAccessTokenProvider _accessTokens = Substitute.For<IAccessTokenProvider>();
    private readonly IRefreshTokenProvider _refreshTokens = Substitute.For<IRefreshTokenProvider>();

    public LoginUserTests()
    {
        _hasher.Verify("hash", Password).Returns(true);
        _accessTokens.Issue(Arg.Any<Account>()).Returns("access-token");
        _refreshTokens.IssueAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new RefreshToken(Guid.NewGuid(), "refresh-token"));
    }

    [Fact]
    public async Task Email_is_normalized_before_lookup()
    {
        var account = AddAccount(verified: true);

        var result = await LoginAsync("  TEST@Mail.com ", Password);

        Assert.True(result.IsSuccess);
        Assert.Equal(account.Id, result.Value.UserId);
    }

    [Fact]
    public async Task Unverified_account_is_reported_only_when_the_password_is_correct()
    {
        AddAccount(verified: false);

        var wrongPassword = await LoginAsync("test@mail.com", "wrong-password");
        var correctPassword = await LoginAsync("test@mail.com", Password);

        AssertPlainUnauthorized(wrongPassword);
        Assert.Equal("login.email_not_verified", correctPassword.Error.Code);
    }

    [Fact]
    public async Task Suspended_account_is_reported_only_when_the_password_is_correct()
    {
        AddAccount(verified: true).Suspend(Now);

        var wrongPassword = await LoginAsync("test@mail.com", "wrong-password");
        var correctPassword = await LoginAsync("test@mail.com", Password);

        AssertPlainUnauthorized(wrongPassword);
        Assert.Equal("login.account_suspended", correctPassword.Error.Code);
    }

    [Fact]
    public async Task Unknown_and_deleted_accounts_get_the_same_answer()
    {
        AddAccount(verified: true).Delete(Now);

        AssertPlainUnauthorized(await LoginAsync("unknown@mail.com", Password));
        AssertPlainUnauthorized(await LoginAsync("test@mail.com", Password));
    }

    [Fact]
    public async Task No_token_is_issued_when_sign_in_is_refused()
    {
        AddAccount(verified: false);

        await LoginAsync("test@mail.com", Password);

        _accessTokens.DidNotReceiveWithAnyArgs().Issue(default!);
        await _refreshTokens.DidNotReceiveWithAnyArgs().IssueAsync(default, TestContext.Current.CancellationToken);
    }

    private Account AddAccount(bool verified)
    {
        var email = EmailAddress.Create("test@mail.com").Value;
        var account = Account.Create(email, "hash", AccountRole.Customer, Now);

        if (verified)
            account.VerifyEmail(Now);

        _accounts.GetByEmailAsync(email, Arg.Any<CancellationToken>()).Returns(account);

        return account;
    }

    private Task<Result<LoginUser.Response>> LoginAsync(string email, string password)
    {
        var handler = new LoginUser.Handler(_accounts, _hasher, _accessTokens, _refreshTokens, NullLogger<LoginUser.Handler>.Instance);

        return handler.Handle(new LoginUser.Command(email, password), TestContext.Current.CancellationToken);
    }

    private static void AssertPlainUnauthorized(Result<LoginUser.Response> result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.Empty(result.Error.Code);
    }
}
