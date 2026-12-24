namespace Vendora.Services.Cart.Application.Carts;

public static class InitializeCart
{
    public sealed record Command(Guid UserId) : ICommand;

    public sealed class Handler(
        ICartRepository cartRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            if (await cartRepository.ExistsByUserId(cmd.UserId, cancellationToken))
            {
                logger.LogInformation("User {UserId} already has a cart. Nothing to do.", cmd.UserId);

                return Result.Success();
            }

            var cart = CartAggregate.Create(cmd.UserId, utcNow);

            cartRepository.Add(cart);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Cart created for user {UserId}.", cmd.UserId);

            return Result.Success();
        }
    }
}