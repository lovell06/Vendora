using Vendora.Services.Cart.Application.Abstractions.Clients;

namespace Vendora.Services.Cart.Application.Carts;

public static class AddCartItem
{
    public sealed record Command(Guid UserId, long ProductVariantId, int Quantity) : ICommand;

    public sealed class Handler(
        ICartRepository cartRepository,
        IUnitOfWork unitOfWork,
        ICatalogServiceClient catalogServiceClient,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var isProductExists = await catalogServiceClient.ProductExistsByIdAsync(cmd.ProductVariantId, cancellationToken);
            if (isProductExists.IsFailure)
                return Result.Failure(isProductExists.Error);

            var cart = await cartRepository.GetWithItemsAsync(cmd.UserId, cancellationToken);

            if (cart is null)
            {
                return Result.Failure(new Error
                {
                    Code = "cart_add_item.not_found",
                    Message = "The user has not initialized a cart.",
                    Type = ErrorType.NotFound
                });
            }

            var itemInCart = cart.Items.SingleOrDefault(i => i.ProductVariantId == cmd.ProductVariantId);
            
            if (itemInCart is not null)
            {
                itemInCart.IncreaseQuantity(cmd.Quantity, utcNow);
            }
            else
            {
                var createItemResult = CartItem.Create(
                    productVariantId: cmd.ProductVariantId,
                    quantity: cmd.Quantity,
                    createdAt: utcNow);

                if (createItemResult.IsFailure)
                    return Result.Failure(createItemResult.Error);

                cart.AddItem(createItemResult.Value, utcNow);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
    }
}