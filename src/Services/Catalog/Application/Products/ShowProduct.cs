namespace Vendora.Services.Catalog.Application.Products;

public static class ShowProduct
{
    public sealed record Command(long Id) : ICommand;

    public static class Errors
    {
        public static readonly Error ProductNotFound = Error.NotFound(
            code: "product_show.not_found",
            message: "Product is not found.");
    }

    public sealed class Handler(
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var product = await productRepository.GetByIdAsync(cmd.Id, cancellationToken);

            if (product is null || product.IsDeleted)
                return Result.Failure(Errors.ProductNotFound);

            product.Show(clock.GetUtcNow());

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Product {ProductId} is now visible.", product.Id);

            return Result.Success();
        }
    }
}
