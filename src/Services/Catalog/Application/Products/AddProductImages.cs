using Vendora.Services.Catalog.Application.Abstractions.Storage;

namespace Vendora.Services.Catalog.Application.Products;

public static class AddProductImages
{
    public sealed record Command(
        long ProductId,
        IReadOnlyList<ProductImageUpload> Images,
        ProductCutoutUploads? Cutouts = null) : ICommand<Response>;

    public sealed record Response(IReadOnlyList<long> ImageIds);

    public sealed class Handler(
        IProductRepository productRepository,
        IObjectStorage objectStorage,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var product = await productRepository.GetWithDetailsAsync(cmd.ProductId, cancellationToken);

            if (product is null || product.IsDeleted)
                return Result<Response>.Failure(UpdateProduct.Errors.ProductNotFound);

            // Checked before the first upload, so that a bad request leaves no files behind.
            var validationError = ProductImageFiles.Validate(cmd.Images, product.Images.Count)
                                  ?? ProductImageFiles.ValidateCutouts(cmd.Cutouts, cmd.Images);
            if (validationError is not null)
                return Result<Response>.Failure(validationError);

            var prefix = $"products/{product.Id}";
            var commitStarted = false;
            var addedImages = new List<ProductImage>();
            var addedImageKeys = new List<string>();

            try
            {
                for (var index = 0; index < cmd.Images.Count; index++)
                {
                    var file = cmd.Images[index];

                    await using var content = file.OpenReadStream();

                    var objectKey = await objectStorage.StoreAsync(
                        content: content,
                        contentType: file.ContentType,
                        prefix: prefix,
                        ct: cancellationToken);

                    addedImageKeys.Add(objectKey);

                    var cutout = await ProductImageFiles.StoreCutoutAsync(
                        objectStorage, cmd.Cutouts, index, file, objectKey, prefix, addedImageKeys, cancellationToken);

                    var imageResult = ProductImage.Create(
                        productId: product.Id,
                        objectKey: objectKey,
                        contentType: file.ContentType,
                        sizeBytes: file.SizeBytes,
                        isPrimary: product.Images.Count == 0,
                        sortedOrder: product.Images.Count + 1,
                        creationDate: utcNow,
                        cutoutObjectKey: cutout?.ObjectKey,
                        cutoutSizeBytes: cutout?.SizeBytes,
                        useCutout: cmd.Cutouts?.DisplayIndexes.Contains(index) ?? false);

                    if (imageResult.IsFailure)
                        return Result<Response>.Failure(imageResult.Error);

                    var addResult = product.AddImage(imageResult.Value, utcNow);
                    if (addResult.IsFailure)
                        return Result<Response>.Failure(addResult.Error);

                    addedImages.Add(imageResult.Value);
                }

                await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                // From here on the images may be saved even if the commit throws, so their files must stay.
                commitStarted = true;

                await transaction.CommitAsync(cancellationToken);
            }
            finally
            {
                if (!commitStarted)
                    await ProductImageFiles.DeleteAsync(objectStorage, addedImageKeys, logger);
            }

            logger.LogInformation(
                "{ImageCount} images added to product {ProductId}.", addedImages.Count, product.Id);

            return Result<Response>.Success(new Response([.. addedImages.Select(image => image.Id)]));
        }
    }
}
