namespace Vendora.Services.Identity.Application.Addresses;

public static class UpdateAddress
{
    public sealed record Command(
        Guid UserId,
        Guid AddressId,
        string? RecipientName,
        string? PhoneNumber,
        string? Province,
        string? District,
        string? Ward,
        string? Street,
        string? Note) : ICommand;

    public sealed class Handler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var detailsResult = AddressDetails.Create(
                recipientName: cmd.RecipientName,
                phoneNumber: cmd.PhoneNumber,
                province: cmd.Province,
                district: cmd.District,
                ward: cmd.Ward,
                street: cmd.Street,
                note: cmd.Note);

            if (detailsResult.IsFailure)
                return Result.Failure(detailsResult.Error);

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

            var user = await userRepository.GetWithAddressesForUpdateAsync(cmd.UserId, cancellationToken);

            if (user is null)
                return Result.Failure(UserErrors.NotFound);

            var result = user.UpdateAddress(cmd.AddressId, detailsResult.Value, clock.GetUtcNow());

            if (result.IsFailure)
                return result;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("Address {AddressId} of user {UserId} updated.", cmd.AddressId, user.Id);

            return Result.Success();
        }
    }
}
