namespace Vendora.Services.Identity.Application.Addresses;

public static class RemoveAddress
{
    public sealed record Command(Guid UserId, Guid AddressId) : ICommand;

    public sealed class Handler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

            var user = await userRepository.GetWithAddressesForUpdateAsync(cmd.UserId, cancellationToken);

            if (user is null)
                return Result.Failure(UserErrors.NotFound);

            var result = user.RemoveAddress(cmd.AddressId, clock.GetUtcNow());

            if (result.IsFailure)
                return result;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("Address {AddressId} of user {UserId} removed.", cmd.AddressId, user.Id);

            return Result.Success();
        }
    }
}
