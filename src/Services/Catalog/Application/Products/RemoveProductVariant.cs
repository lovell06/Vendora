namespace Vendora.Services.Catalog.Application.Products;

public static class RemoveProductVariant
{
    public sealed record Command(long ProductId, long VariantId) : ICommand;

    public sealed class Handler(
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var product = await productRepository.GetWithDetailsAsync(cmd.ProductId, cancellationToken);

            if (product is null || product.IsDeleted)
                return Result.Failure(UpdateProduct.Errors.ProductNotFound);

            var result = product.RemoveVariant(cmd.VariantId, clock.GetUtcNow());

            if (result.IsFailure)
                return result;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Variant {VariantId} removed from product {ProductId}.", cmd.VariantId, product.Id);

            return Result.Success();
        }
    }
}
