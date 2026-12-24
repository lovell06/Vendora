namespace Vendora.Services.Catalog.Application.Products;

public static class DiscontinueProduct
{
    public sealed record Command(long Id) : ICommand;

    public sealed class Handler(
        IProductRepository productRepository,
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
                return Result.Failure(new Error
                {
                    Code = "product_discontinue.failed",
                    Message = "Cannot discontinue the product never existed or deleted.",
                    Type = ErrorType.NotFound
                });
            }

            product.Discontinue(utcNow);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Product {ProductId} discontinued.", product.Id);

            return Result.Success();
        }
    }
}
