namespace Vendora.Services.Cart.Application.Carts;

public static class RemoveCartItem
{
    public sealed record Command(Guid UserId, long ProductVariantId) : ICommand;

    public sealed class Handler(
    ICartRepository cartRepository,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<Command>
    {
        // Does not ask Catalog, so that an item that is no longer on sale can still be removed.
        public Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            return unitOfWork.SaveWithRetryAsync(() => RemoveAsync(cmd, cancellationToken), cancellationToken);
        }

        private async Task<Result> RemoveAsync(Command cmd, CancellationToken cancellationToken)
        {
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

            cart.RemoveItem(removedItem, clock.GetUtcNow());

            return Result.Success();
        }
    }
}