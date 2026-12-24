namespace Vendora.Services.Catalog.Application.Categories;

public static class DeleteCategory
{
    public sealed record Command(int Id) : ICommand;

    public sealed class Handler(
        ICategoryRepository categoryRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var category = await categoryRepository.GetByIdAsync(cmd.Id, cancellationToken);

            if (category is null)
            {
                return Result.Failure(new Error
                {
                    Code = "category_delete.failed",
                    Message = "Category is not found.",
                    Type = ErrorType.NotFound
                });
            }

            category.Delete(utcNow);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Category {CategoryId} deleted.", category.Id);

            return Result.Success();
        }
    }
}
