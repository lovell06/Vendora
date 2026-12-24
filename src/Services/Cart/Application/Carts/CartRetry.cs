namespace Vendora.Services.Cart.Application.Carts;

internal static class CartRetry
{
    private const int MaxRetries = 3;

    // change must load the cart itself, because it runs again after a conflict with another request.
    internal static async Task<Result> SaveWithRetryAsync(
        this IUnitOfWork unitOfWork,
        Func<Task<Result>> change,
        CancellationToken ct)
    {
        for (var attempt = 0; attempt <= MaxRetries; attempt++)
        {
            var result = await change();
            if (result.IsFailure)
                return result;

            if (await unitOfWork.TrySaveChangesAsync(ct))
                return result;
        }

        return Result.Failure(CartErrors.ConcurrencyConflict);
    }
}
