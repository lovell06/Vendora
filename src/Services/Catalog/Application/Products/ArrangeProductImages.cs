namespace Vendora.Services.Catalog.Application.Products;

public static class ArrangeProductImages
{
    // OrderedImageIds must name every image of the product.
    public sealed record Command(
        long ProductId,
        IReadOnlyList<long> OrderedImageIds,
        long PrimaryImageId) : ICommand;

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

            var reorderResult = product.ReorderImages([.. cmd.OrderedImageIds], clock.GetUtcNow());
            if (reorderResult.IsFailure)
                return reorderResult;

            var primaryResult = product.SetPrimaryImage(cmd.PrimaryImageId);
            if (primaryResult.IsFailure)
                return primaryResult;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Images of product {ProductId} rearranged.", product.Id);

            return Result.Success();
        }
    }
}
