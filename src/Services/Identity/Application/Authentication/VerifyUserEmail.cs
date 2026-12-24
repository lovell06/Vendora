namespace Vendora.Services.Identity.Application.Authentication;

public static class VerifyUserEmail
{
    public sealed record Command(Guid UserId, string Token) : ICommand;

    public class Handler(
        IAccountRepository accountRepository,
        IUnitOfWork unitOfWork,
        IEmailVerificationTokenProvider tokenProvider,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command command, CancellationToken cancellationToken)
        {
            var now = clock.GetUtcNow();

            if (command.UserId == Guid.Empty)
            {
                return Result.Failure(new Error
                {
                    Code = "email_verification.user_id_empty",
                    Message = "User id required.",
                    Type = ErrorType.Validation
                });
            }

            if (string.IsNullOrWhiteSpace(command.Token))
            {
                return Result.Failure(new Error
                {
                    Code = "email_verification.token_empty",
                    Message = "Email verification token is required.",
                    Type = ErrorType.Validation
                });
            }

            var account = await accountRepository.GetByIdAsync(command.UserId, cancellationToken);

            if (account is null)
            {
                logger.LogInformation("Email verification for unknown account {AccountId}.", command.UserId);

                return Result.Failure(new Error
                {
                    Code = "email_verification.failed",
                    Message = "The email verification token is invalid or expired.",
                    Type = ErrorType.Unauthorized
                });
            }

            var isValid = await tokenProvider.ValidateAsync(
                userId: account.Id, 
                token: command.Token, 
                cancellationToken: cancellationToken);

            if (!isValid)
            {
                logger.LogInformation("Email verification token of account {AccountId} is invalid or expired.", account.Id);

                return Result.Failure(new Error
                {
                    Code = "email_verification.failed",
                    Message = "The email verification token is invalid or expired.",
                    Type = ErrorType.Unauthorized
                });
            }

            account.VerifyEmail(now);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await tokenProvider.RevokeAsync(account.Id, cancellationToken);

            logger.LogInformation("Account {AccountId} verified its email.", account.Id);

            return Result.Success();
        }
    }
}
