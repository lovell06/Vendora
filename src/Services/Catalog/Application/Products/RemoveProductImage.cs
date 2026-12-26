using Vendora.Services.Catalog.Application.Abstractions.Storage;

namespace Vendora.Services.Catalog.Application.Products;

public static class RemoveProductImage
{
    public sealed record Command(long ProductId, long ImageId) : ICommand;

    public sealed class Handler(
        IProductRepository productRepository,
        IObjectStorage objectStorage,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var product = await productRepository.GetWithDetailsAsync(cmd.ProductId, cancellationToken);

            if (product is null || product.IsDeleted)
                return Result.Failure(UpdateProduct.Errors.ProductNotFound);

            var objectKeys = product.Images.SingleOrDefault(image => image.Id == cmd.ImageId)?.ObjectKeys ?? [];

            var result = product.RemoveImage(cmd.ImageId, clock.GetUtcNow());
            if (result.IsFailure)
                return result;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Image {ImageId} removed from product {ProductId}.", cmd.ImageId, product.Id);

            // Only after the commit: a file without a row is harmless, a row without a file is a broken image.
            await ProductImageFiles.DeleteAsync(objectStorage, objectKeys, logger);

            return Result.Success();
        }
    }
}
