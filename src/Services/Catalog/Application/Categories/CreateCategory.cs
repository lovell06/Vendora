namespace Vendora.Services.Catalog.Application.Categories;

public static class CreateCategory
{
    public sealed record Command(string Name) : ICommand;

    public sealed class Handler(
        ICategoryRepository categoryRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command command, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var createdCategoryResult = Category.Create(command.Name, utcNow);

            if (createdCategoryResult.IsFailure)
            {
                return Result.Failure(createdCategoryResult.Error);
            }

            categoryRepository.Add(createdCategoryResult.Value);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Category {CategoryId} created.", createdCategoryResult.Value.Id);

            return Result.Success();
        }
    }
}
