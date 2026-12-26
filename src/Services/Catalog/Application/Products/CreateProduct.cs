using Vendora.Services.Catalog.Application.Abstractions.Storage;

namespace Vendora.Services.Catalog.Application.Products;

public static class CreateProduct
{
    public sealed record Command(
        string Name,
        string? Description,
        string Brand,
        int CategoryId,
        string Currency,
        bool IsVisible,
        IReadOnlyList<ProductVariantDto> ProductVariants,
        IReadOnlyList<ProductImageUploadDto> ProductImageUploads,
        ProductCutoutUploads? Cutouts = null) : ICommand<Response>;

    public sealed record Response(long ProductId);

    public sealed record ProductImageUploadDto(
        Func<Stream> OpenReadStream,
        string ContentType,
        long SizeBytes,
        bool IsPrimary) : ProductImageUpload(OpenReadStream, ContentType, SizeBytes);

    public sealed class ProductVariantDto
    {
        public required string Sku { get; init; }
        public required string Name { get; init; }
        public required decimal Price { get; init; }
        public required IReadOnlyList<int> ImageIndexes { get; init; }
    }

    public sealed class Handler(
        IProductRepository productRepository,
        ICategoryRepository categoryRepository,
        IIntegrationEventOutbox integrationEventOutbox,
        IObjectStorage objectStorage,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command command, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            // All input checks run before anything is written to the database or
            // uploaded to storage, so a bad request never leaves orphan blobs behind.
            var validationError = Validate(command);
            if (validationError is not null)
            {
                return Result<Response>.Failure(validationError);
            }

            if (!await categoryRepository.ExistsByIdAsync(command.CategoryId, cancellationToken))
            {
                return Result<Response>.Failure(new Error
                {
                    Code = "product_creation.category_is_not_exists",
                    Message = "Category is not exists.",
                    Type = ErrorType.Validation
                });
            }

            var createdProductResult = Product.Create(
                name: command.Name,
                description: command.Description,
                brand: command.Brand,
                categoryId: command.CategoryId,
                currency: command.Currency,
                isVisible: command.IsVisible,
                createdAt: utcNow);

            if (createdProductResult.IsFailure)
            {
                return Result<Response>.Failure(createdProductResult.Error);
            }

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

            var product = createdProductResult.Value;

            productRepository.Add(product);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            var prefix = $"products/{product.Id}";
            var commitStarted = false;
            var addedImageKeys = new List<string>();
            try
            {
                for (var index = 0; index < command.ProductImageUploads.Count; ++index)
                {
                    var file = command.ProductImageUploads[index];

                    await using var fileContent = file.OpenReadStream();

                    var objectKey = await objectStorage.StoreAsync(
                        content: fileContent,
                        contentType: file.ContentType,
                        prefix: prefix,
                        ct: cancellationToken);

                    addedImageKeys.Add(objectKey);

                    var cutout = await ProductImageFiles.StoreCutoutAsync(
                        objectStorage, command.Cutouts, index, file, objectKey, prefix, addedImageKeys, cancellationToken);

                    var createProductImageResult = ProductImage.Create(
                        productId: product.Id,
                        objectKey: objectKey,
                        contentType: file.ContentType,
                        sizeBytes: file.SizeBytes,
                        isPrimary: file.IsPrimary,
                        sortedOrder: index + 1,
                        creationDate: utcNow,
                        cutoutObjectKey: cutout?.ObjectKey,
                        cutoutSizeBytes: cutout?.SizeBytes,
                        useCutout: command.Cutouts?.DisplayIndexes.Contains(index) ?? false);

                    if (createProductImageResult.IsFailure)
                        return Result<Response>.Failure(createProductImageResult.Error);

                    var addImageResult = product.AddImage(createProductImageResult.Value, utcNow);

                    if (addImageResult.IsFailure)
                        return Result<Response>.Failure(addImageResult.Error);
                }

                try
                {
                    await unitOfWork.SaveChangesAsync(cancellationToken);

                    // outboxRepository.Add(new ProductCreatedEvent
                    // {
                    //     Id = Guid.CreateVersion7(),
                    //     OccurredAt = utcNow,
                    //     ProductId = product.Id
                    // }, utcNow);

                    foreach (var productVariant in command.ProductVariants)
                    {
                        var createVariantResult = ProductVariant.Create(
                            sku: productVariant.Sku,
                            name: productVariant.Name,
                            price: productVariant.Price,
                            productId: product.Id,
                            createdAt: utcNow);

                        if (createVariantResult.IsFailure)
                        {
                            await transaction.RollbackAsync(cancellationToken);
                            return Result<Response>.Failure(createVariantResult.Error);
                        }

                        var variant = createVariantResult.Value;

                        for (var index = 0; index < productVariant.ImageIndexes.Count; index++)
                        {
                            var imageId = productVariant.ImageIndexes[index];
                            var assignedImage = product.Images[imageId];

                            var assignImageResult = product.AssignImageToVariant(
                                image: assignedImage,
                                variant: variant,
                                isPrimary: index == 0,
                                updatedAt: utcNow);

                            if (assignImageResult.IsFailure)
                                return Result<Response>.Failure(assignImageResult.Error);
                        }

                        var addVariantResult = product.AddVariant(variant, utcNow);

                        if (!addVariantResult.IsFailure) continue;
                        await transaction.RollbackAsync(cancellationToken);
                        return Result<Response>.Failure(addVariantResult.Error);
                    }

                    await unitOfWork.SaveChangesAsync(cancellationToken);

                    foreach (var productVariant in product.Variants)
                    {
                        integrationEventOutbox.Add(new ProductVariantAddedEvent
                        {
                            Id = Guid.CreateVersion7(),
                            OccurredAt = utcNow,
                            ProductId = product.Id,
                            Sku = productVariant.Sku,
                            VariantId = productVariant.Id
                        }, utcNow);
                    }

                    await unitOfWork.SaveChangesAsync(cancellationToken);

                    commitStarted = true;

                    await transaction.CommitAsync(cancellationToken);
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    throw;
                }
            }
            finally
            {
                if (!commitStarted)
                    await ProductImageFiles.DeleteAsync(objectStorage, addedImageKeys, logger);
            }

            logger.LogInformation(
                "Product {ProductId} created with {VariantCount} variants.", product.Id, product.Variants.Count);

            return Result<Response>.Success(new Response(product.Id));
        }

        private static Error? Validate(Command command)
        {
            var images = command.ProductImageUploads;

            var imagesError = ProductImageFiles.Validate(images, existingCount: 0)
                              ?? ProductImageFiles.ValidateCutouts(command.Cutouts, images);
            if (imagesError is not null)
                return imagesError;

            if (command.ProductVariants.Count == 0)
                return Error.Validation(
                    code: "product_creation.variants_empty",
                    message: "The product requires at least one variant.");

            var skus = new HashSet<string>();

            foreach (var variant in command.ProductVariants)
            {
                // The product has no ID yet; this only runs the rules of a variant.
                var variantResult = ProductVariant.Create(
                    sku: variant.Sku,
                    name: variant.Name,
                    price: variant.Price,
                    productId: 0,
                    createdAt: DateTimeOffset.MinValue);

                if (variantResult.IsFailure)
                    return variantResult.Error;

                if (!skus.Add(variantResult.Value.Sku))
                    return Errors.ProductVariantExistsBySku;

                var indexes = variant.ImageIndexes;

                foreach (var imageIndex in indexes)
                {
                    if (imageIndex < 0 || imageIndex >= images.Count)
                        return Error.Validation(
                            code: "product_creation.image_index_out_of_range",
                            message: $"Variant '{variant.Sku}' references image index {imageIndex}, but only indexes 0 to {images.Count - 1} exist.");
                }

                if (indexes.Distinct().Count() != indexes.Count)
                    return Error.Validation(
                        code: "product_creation.image_index_duplicated",
                        message: $"Variant '{variant.Sku}' references the same image more than once.");
            }

            return null;
        }
    }
}
