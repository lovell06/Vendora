namespace Vendora.Services.Ordering.Application.Orders;

public static class ListOrders
{
    public const int MaxSize = 100;

    // Without a status, orders in every status are returned.
    public sealed record Query(
        Guid UserId, int Page, int Size, IReadOnlyList<string>? Statuses = null) : IQuery<Response>;

    public sealed record Response(IReadOnlyList<OrderSummaryDto> Items, int Page, int Size, int TotalCount);

    public sealed record OrderSummaryDto(
        long Id,
        string Status,
        string Currency,
        decimal Total,
        DateTimeOffset CreatedAt,
        FirstItemDto FirstItem,
        int ItemCount);

    // Lets a list describe an order as "Phone and 2 more" without reading every order.
    public sealed record FirstItemDto(
        long ProductId,
        long ProductVariantId,
        string ProductName,
        string VariantName);

    public interface IQueryService
    {
        Task<Response> ExecuteAsync(Query query, IReadOnlyCollection<OrderStatus> statuses, CancellationToken ct);
    }

    public static class Errors
    {
        public static readonly Error InvalidPageNumber = new()
        {
            Code = "listing_orders.invalid_page_number",
            Message = "Page number must be greater than zero and not too large.",
            Type = ErrorType.Validation
        };

        public static readonly Error InvalidPageSize = new()
        {
            Code = "listing_orders.invalid_page_size",
            Message = $"Page size must be from 1 to {MaxSize}.",
            Type = ErrorType.Validation
        };

        public static readonly Error InvalidStatus = new()
        {
            Code = "listing_orders.invalid_status",
            Message = $"Status must be one of: {string.Join(", ", Enum.GetNames<OrderStatus>())}.",
            Type = ErrorType.Validation
        };
    }

    public sealed class Handler(IQueryService queryService) : IQueryHandler<Query, Response>
    {
        // Enum.Parse would also accept numbers.
        private static readonly Dictionary<string, OrderStatus> StatusesByName =
            Enum.GetValues<OrderStatus>().ToDictionary(status => status.ToString(), StringComparer.OrdinalIgnoreCase);

        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            if (query.Size is < 1 or > MaxSize)
                return Result<Response>.Failure(Errors.InvalidPageSize);

            // The product of both must fit in the int that the database query skips by.
            if (query.Page < 1 || query.Page > int.MaxValue / query.Size)
                return Result<Response>.Failure(Errors.InvalidPageNumber);

            var statuses = new HashSet<OrderStatus>();

            foreach (var name in query.Statuses ?? [])
            {
                if (string.IsNullOrEmpty(name))
                    continue;

                if (!StatusesByName.TryGetValue(name, out var status))
                    return Result<Response>.Failure(Errors.InvalidStatus);

                statuses.Add(status);
            }

            var response = await queryService.ExecuteAsync(query, statuses, cancellationToken);

            return Result<Response>.Success(response);
        }
    }
}
