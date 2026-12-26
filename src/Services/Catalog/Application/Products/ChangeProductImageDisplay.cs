namespace Vendora.Services.Catalog.Application.Products;

// Chooses whether the store shows an image with or without its background.
public static class ChangeProductImageDisplay
{
    public sealed record Command(long ProductId, long ImageId, bool UseCutout) : ICommand;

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

            var result = product.ShowImageCutout(cmd.ImageId, cmd.UseCutout, clock.GetUtcNow());
            if (result.IsFailure)
                return result;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Image {ImageId} of product {ProductId} is shown {Version}.",
                cmd.ImageId, product.Id, cmd.UseCutout ? "without its background" : "as uploaded");

            return Result.Success();
        }
    }
}
