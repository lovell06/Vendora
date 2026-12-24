namespace Vendora.Services.Catalog.Application.Products;

public static class AddProductVariant
{
    public sealed record Command(
        long ProductId,
        string Sku,
        string Name,
        decimal Price,
        IReadOnlyList<long> ImageIds) : ICommand<Response>;

    public sealed record Response(long VariantId);

    public sealed class Handler(
        IProductRepository productRepository,
        IIntegrationEventOutbox integrationEventOutbox,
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

            var variantResult = ProductVariant.Create(
                sku: cmd.Sku,
                name: cmd.Name,
                price: cmd.Price,
                productId: product.Id,
                createdAt: utcNow);

            if (variantResult.IsFailure)
                return Result<Response>.Failure(variantResult.Error);

            var variant = variantResult.Value;

            var addResult = product.AddVariant(variant, utcNow);
            if (addResult.IsFailure)
                return Result<Response>.Failure(addResult.Error);

            var imagesResult = product.SetVariantImages(variant, cmd.ImageIds, utcNow);
            if (imagesResult.IsFailure)
                return Result<Response>.Failure(imagesResult.Error);

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

            // The first save gives the variant its ID, which the event needs.
            await unitOfWork.SaveChangesAsync(cancellationToken);

            integrationEventOutbox.Add(new ProductVariantAddedEvent
            {
                Id = Guid.CreateVersion7(),
                OccurredAt = utcNow,
                ProductId = product.Id,
                VariantId = variant.Id,
                Sku = variant.Sku
            }, utcNow);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("Variant {VariantId} added to product {ProductId}.", variant.Id, product.Id);

            return Result<Response>.Success(new Response(variant.Id));
        }
    }
}
