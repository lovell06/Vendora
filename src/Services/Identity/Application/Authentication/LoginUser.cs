namespace Vendora.Services.Identity.Application.Authentication;

public static class LoginUser
{
    public sealed record Command(string Email, string Password) : ICommand<Response>;

    public sealed record Response(Guid UserId, string AccessToken, RefreshToken RefreshToken);

    public class Handler(
        IUserRepository userRepository,
        IPasswordHashProvider passwordHashProvider,
        IAccessTokenProvider accessTokenProvider,
        IRefreshTokenProvider refreshTokenProvider) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command command, CancellationToken cancellationToken)
        {
            var emailResult = EmailAddress.Create(command.Email);

            if (emailResult.IsFailure)
                return Result<Response>.Failure(Error.Unauthorized());

            var user = await userRepository.GetByEmailAsync(emailResult.Value.Value, cancellationToken);

            // Check the password first so that only its owner can learn the state of the account.
            if (user is null || !passwordHashProvider.Verify(user.PasswordHash, command.Password))
                return Result<Response>.Failure(Error.Unauthorized());

            if (user.Status is UserStatus.Suspended)
                return Result<Response>.Failure(Error.Forbidden(
                    code: "login.account_suspended",
                    message: "This account is suspended."));

            if (user.Status is not UserStatus.Active)
                return Result<Response>.Failure(Error.Unauthorized());

            if (!user.IsEmailVerified)
                return Result<Response>.Failure(Error.Forbidden(
                    code: "login.email_not_verified",
                    message: "Email is not verified."));

            var accessToken = accessTokenProvider.Issue(user);
            var refreshToken = await refreshTokenProvider.IssueAsync(user.Id, cancellationToken);

            return Result<Response>.Success(new Response(
                user.Id,
                accessToken,
                refreshToken));
        }
    }
}
