namespace Vendora.Services.Identity.Application.Users;

// Email and role belong to the account and cannot be changed here.
public static class UpdateMyProfile
{
    public sealed record Command(Guid UserId, string? FullName, string? PhoneNumber) : ICommand;

    public sealed class Handler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var user = await userRepository.GetByIdAsync(cmd.UserId, cancellationToken);

            if (user is null)
                return Result.Failure(UserErrors.NotFound);

            var result = user.Rename(cmd.FullName, utcNow);

            if (result.IsFailure)
                return result;

            result = user.ChangePhoneNumber(cmd.PhoneNumber, utcNow);

            if (result.IsFailure)
                return result;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Profile of user {UserId} updated.", user.Id);

            return Result.Success();
        }
    }
}
