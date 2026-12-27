namespace Vendora.Services.Identity.Application.Addresses;

public static class AddAddress
{
    public sealed record Command(
        Guid UserId,
        string? RecipientName,
        string? PhoneNumber,
        string? Province,
        string? District,
        string? Ward,
        string? Street,
        string? Note) : ICommand<Response>;

    public sealed record Response(Guid AddressId);

    public sealed class Handler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command cmd, CancellationToken cancellationToken)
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
                return Result<Response>.Failure(detailsResult.Error);

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

            var user = await userRepository.GetWithAddressesForUpdateAsync(cmd.UserId, cancellationToken);

            if (user is null)
                return Result<Response>.Failure(UserErrors.NotFound);

            var addressResult = user.AddAddress(detailsResult.Value, clock.GetUtcNow());

            if (addressResult.IsFailure)
                return Result<Response>.Failure(addressResult.Error);

            var addressId = addressResult.Value.Id;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("Address {AddressId} added for user {UserId}.", addressId, user.Id);

            return Result<Response>.Success(new Response(addressId));
        }
    }
}
