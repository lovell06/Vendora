namespace Vendora.Services.Identity.Application.Authentication;

public static class LoginUser
{
    public sealed record Command(string Email, string Password) : ICommand<Response>;

    public sealed record Response(Guid UserId, string AccessToken, RefreshToken RefreshToken);

    public class Handler(
        IAccountRepository accountRepository,
        IPasswordHashProvider passwordHashProvider,
        IAccessTokenProvider accessTokenProvider,
        IRefreshTokenProvider refreshTokenProvider,
        ILogger<Handler> logger) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command command, CancellationToken cancellationToken)
        {
            var emailResult = EmailAddress.Create(command.Email);

            if (emailResult.IsFailure)
                return Result<Response>.Failure(Error.Unauthorized());

            var account = await accountRepository.GetByEmailAsync(emailResult.Value, cancellationToken);

            // Check the password first so that only its owner can learn the state of the account.
            // The response does not say which part was wrong. Only the log does.
            if (account is null || !passwordHashProvider.Verify(account.PasswordHash, command.Password))
            {
                if (account is null)
                    logger.LogInformation("Sign-in refused: no account has this email.");
                else
                    logger.LogInformation("Sign-in refused: wrong password for account {AccountId}.", account.Id);

                return Result<Response>.Failure(Error.Unauthorized());
            }

            var signInResult = account.EnsureCanSignIn();

            if (signInResult.IsFailure)
                return Result<Response>.Failure(signInResult.Error);

            var accessToken = accessTokenProvider.Issue(account);
            var refreshToken = await refreshTokenProvider.IssueAsync(account.Id, cancellationToken);

            logger.LogInformation("Account {AccountId} signed in.", account.Id);

            return Result<Response>.Success(new Response(
                account.Id,
                accessToken,
                refreshToken));
        }
    }
}
