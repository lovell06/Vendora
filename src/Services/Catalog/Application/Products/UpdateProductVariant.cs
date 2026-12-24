namespace Vendora.Services.Catalog.Application.Products;

// The SKU cannot change: orders and stock refer to it.
public static class UpdateProductVariant
{
    public sealed record Command(
        long ProductId,
        long VariantId,
        string Name,
        decimal Price,
        IReadOnlyList<long> ImageIds) : ICommand;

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

            var result = product.UpdateVariant(cmd.VariantId, cmd.Name, cmd.Price, cmd.ImageIds, clock.GetUtcNow());

            if (result.IsFailure)
                return result;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Variant {VariantId} updated in product {ProductId}.", cmd.VariantId, product.Id);

            return Result.Success();
        }
    }
}
