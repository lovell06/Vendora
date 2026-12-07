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
            if (!await userRepository.IsEmailVerification(command.Email, cancellationToken))
                return Result<Response>.Failure(Error.Unauthorized());

            var user = await userRepository.GetByEmailAsync(command.Email, cancellationToken);

            if (user is null)
                return Result<Response>.Failure(Error.Unauthorized());

            if (user.Status is not UserStatus.Active)
                return Result<Response>.Failure(Error.Unauthorized());

            if (!passwordHashProvider.Verify(user.PasswordHash, command.Password))
                return Result<Response>.Failure(Error.Unauthorized());

            var accessToken = accessTokenProvider.Issue(user);
            var refreshToken = await refreshTokenProvider.IssueAsync(user.Id, cancellationToken);

            return Result<Response>.Success(new Response(
                user.Id,
                accessToken,
                refreshToken));
        }
    }
}
