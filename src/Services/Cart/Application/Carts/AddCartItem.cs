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
            var variantResult = await catalogServiceClient.GetVariantAsync(cmd.ProductVariantId, cancellationToken);
            if (variantResult.IsFailure)
                return Result.Failure(variantResult.Error);

            if (!variantResult.Value.IsPurchasable)
                return Result.Failure(CartErrors.ItemUnavailable);

            return await unitOfWork.SaveWithRetryAsync(() => AddAsync(cmd, cancellationToken), cancellationToken);
        }

        private async Task<Result> AddAsync(Command cmd, CancellationToken cancellationToken)
        {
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

            return cart.AddItem(cmd.ProductVariantId, cmd.Quantity, clock.GetUtcNow());
        }
    }
}