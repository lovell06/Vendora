namespace Vendora.Services.Catalog.Application.Products;

// What an admin sees. ListProducts is the storefront version.
public static class ListManagedProducts
{
    public const int MaxSize = 100;

    // Every state except Deleted leaves out deleted products.
    public enum ProductState
    {
        Visible,
        Hidden,
        Discontinued,
        Deleted
    }

    // Without a state, every product that is not deleted is returned.
    public sealed record Query(
        int Page,
        int Size,
        string? Search = null,
        int? CategoryId = null,
        string? State = null) : IQuery<Response>;

    public sealed record Response(int Page, int TotalCount, IReadOnlyList<ProductDto> Products);

    public sealed record ProductDto(
        long Id,
        string Name,
        string Brand,
        CategoryDto Category,
        decimal MinPrice,
        decimal MaxPrice,
        string Currency,
        string? ImageUrl,
        bool ImageIsCutout,
        int VariantCount,
        string Status,
        bool IsVisible,
        DateTimeOffset CreatedAt,
        DateTimeOffset? UpdatedAt,
        DateTimeOffset? DeletedAt);

    public sealed record CategoryDto(int Id, string Name);

    public static class Errors
    {
        public static readonly Error InvalidPaging = Error.Validation(
            code: "product_management.invalid_paging",
            message: $"Page must be at least 1 and size must be from 1 to {MaxSize}.");

        public static readonly Error InvalidState = Error.Validation(
            code: "product_management.invalid_state",
            message: "State must be visible, hidden, discontinued or deleted.");
    }

    public interface IQueryService
    {
        Task<Response> ExecuteAsync(Query query, ProductState? state, CancellationToken cancellationToken);
    }

    public sealed class Handler(IQueryService queryService) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            // The product of both must fit in the int that the database query skips by.
            if (query.Page < 1 || query.Size is < 1 or > MaxSize || query.Page > int.MaxValue / query.Size)
                return Result<Response>.Failure(Errors.InvalidPaging);

            if (!TryParseState(query.State, out var state))
                return Result<Response>.Failure(Errors.InvalidState);

            return Result<Response>.Success(await queryService.ExecuteAsync(query, state, cancellationToken));
        }

        private static bool TryParseState(string? text, out ProductState? state)
        {
            state = text?.ToLowerInvariant() switch
            {
                "visible" => ProductState.Visible,
                "hidden" => ProductState.Hidden,
                "discontinued" => ProductState.Discontinued,
                "deleted" => ProductState.Deleted,
                _ => null
            };

            return state is not null || string.IsNullOrEmpty(text);
        }
    }
}
