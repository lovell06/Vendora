namespace Vendora.Services.Catalog.Application.Products;

public static class UpdateProduct
{
    public sealed record Command(
        long Id,
        string Name,
        string? Description,
        string Brand,
        int CategoryId) : ICommand;

    public static class Errors
    {
        public static readonly Error ProductNotFound = new()
        {
            Code = "product_update.not_found",
            Message = "Product is not found.",
            Type = ErrorType.NotFound
        };

        public static readonly Error CategoryNotFound = new()
        {
            Code = "product_creation.category_is_not_exists",
            Message = "Category is not exists.",
            Type = ErrorType.Validation
        };
    }

    public sealed class Handler(
        IProductRepository productRepository,
        ICategoryRepository categoryRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var product = await productRepository.GetByIdAsync(cmd.Id, cancellationToken);
            if (product is null || product.IsDeleted)
            {
                logger.LogWarning(
                    "Product update rejected because product {ProductId} does not exist or is deleted.",
                    cmd.Id);

                return Result.Failure(Errors.ProductNotFound);
            }

            if (cmd.CategoryId != product.CategoryId
                && !await categoryRepository.ExistsByIdAsync(cmd.CategoryId, cancellationToken))
            {
                logger.LogWarning("Product update rejected because category {CategoryId} does not exist.", cmd.CategoryId);

                return Result.Failure(Errors.CategoryNotFound);
            }

            var result = Update(product, cmd, utcNow);

            if (result.IsFailure)
            {
                logger.LogWarning("Product update rejected: {ErrorCode}", result.Error.Code);
                return result;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }

        // Stops at the first broken rule. The caller must not save in that case.
        private static Result Update(Product product, Command cmd, DateTimeOffset utcNow)
        {
            var result = product.Rename(cmd.Name, utcNow);
            if (result.IsFailure)
                return result;

            result = product.ChangeDescription(cmd.Description, utcNow);
            if (result.IsFailure)
                return result;

            result = product.ChangeBrand(cmd.Brand, utcNow);
            if (result.IsFailure)
                return result;

            return product.ChangeCategory(cmd.CategoryId, utcNow);
        }
    }
}
