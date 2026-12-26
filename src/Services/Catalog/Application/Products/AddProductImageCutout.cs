using Vendora.Services.Catalog.Application.Abstractions.Clients.Imaging;
using Vendora.Services.Catalog.Application.Abstractions.Storage;

namespace Vendora.Services.Catalog.Application.Products;

// Removes the background of an image that a product already has. The store keeps showing the version it showed.
public static class AddProductImageCutout
{
    public sealed record Command(long ProductId, long ImageId) : ICommand;

    public static class Errors
    {
        public static readonly Error FileNotFound = Error.NotFound(
            code: "product_image.file_not_found",
            message: "The file of this image is no longer in storage.");
    }

    public sealed class Handler(
        IProductRepository productRepository,
        IObjectStorage objectStorage,
        IImageBackgroundRemover backgroundRemover,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var product = await productRepository.GetWithDetailsAsync(cmd.ProductId, cancellationToken);

            if (product is null || product.IsDeleted)
                return Result.Failure(UpdateProduct.Errors.ProductNotFound);

            var image = product.Images.SingleOrDefault(image => image.Id == cmd.ImageId);
            if (image is null)
                return Result.Failure(Domain.Products.Errors.ProductImageNotFound);

            await using var original = await objectStorage.ReadAsStreamAsync(image.ObjectKey, cancellationToken);
            if (original is null)
                return Result.Failure(Errors.FileNotFound);

            var cutoutResult = await backgroundRemover.RemoveAsync(
                new ProductImageUpload(() => original, image.ContentType, image.SizeBytes), cancellationToken);

            if (cutoutResult.IsFailure)
                return Result.Failure(cutoutResult.Error);

            var previousKeys = image.ObjectKeys;
            string? addedKey = null;
            var commitStarted = false;

            try
            {
                if (cutoutResult.Value is { } cutout)
                {
                    using var content = new MemoryStream(cutout);

                    addedKey = await objectStorage.StoreAsync(
                        content: content,
                        contentType: ProductImageFiles.CutoutContentType,
                        prefix: $"products/{product.Id}",
                        ct: cancellationToken);
                }

                // Without a cutout, the original has no background, so it is used for both.
                var result = product.SetImageCutout(
                    image.Id,
                    addedKey ?? image.ObjectKey,
                    cutoutResult.Value?.Length ?? image.SizeBytes,
                    clock.GetUtcNow());

                if (result.IsFailure)
                    return result;

                await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                // From here on the cutout may be saved even if the commit throws, so its file must stay.
                commitStarted = true;

                await transaction.CommitAsync(cancellationToken);
            }
            finally
            {
                if (!commitStarted && addedKey is not null)
                    await ProductImageFiles.DeleteAsync(objectStorage, [addedKey], logger);
            }

            logger.LogInformation(
                "Background removed from image {ImageId} of product {ProductId}.", image.Id, product.Id);

            // The cutout that was replaced, if any.
            await ProductImageFiles.DeleteAsync(objectStorage, [.. previousKeys.Except(image.ObjectKeys)], logger);

            return Result.Success();
        }
    }
}
