namespace Vendora.Services.Cart.Application.Carts;

public static class RemoveCartItem
{
    public sealed record Command(Guid UserId, long ProductVariantId) : ICommand;

    public sealed class Handler(
    ICartRepository cartRepository,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var cart = await cartRepository.GetWithItemsAsync(cmd.UserId, cancellationToken);

            if (cart is null)
            {
                return Result.Failure(new Error
                {
                    Code = "cart_remove_item.not_found",
                    Message = "The user has not initialized a cart.",
                    Type = ErrorType.NotFound
                });
            }

            var removedItem = cart.Items.SingleOrDefault(item => item.ProductVariantId == cmd.ProductVariantId);
            
            if (removedItem is null)
            {
                return Result.Success();
            }

            cart.RemoveItem(removedItem, utcNow);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
    }
}