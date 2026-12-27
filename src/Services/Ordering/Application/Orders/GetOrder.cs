namespace Vendora.Services.Ordering.Application.Orders;

public static class GetOrder
{
    public sealed record Query(Guid UserId, long OrderId) : IQuery<Response>;

    public sealed record Response(OrderDetailDto Order);

    // ShippingAddress is null only for legacy orders.
    public sealed record OrderDetailDto(
        long Id,
        string Status,
        bool CanCancel,
        string? CancelReason,
        string Currency,
        decimal Subtotal,
        decimal ShippingFee,
        decimal Total,
        string PaymentMethod,
        string PaymentStatus,
        DateTimeOffset? PaymentExpiresAt,
        DateTimeOffset? PaidAt,
        string? Carrier,
        string? TrackingCode,
        DateTimeOffset CreatedAt,
        ShippingAddressDto? ShippingAddress,
        IReadOnlyList<OrderItemDto> Items,
        IReadOnlyList<StatusChangeDto> History);

    public sealed record ShippingAddressDto(
        string RecipientName,
        string PhoneNumber,
        string Province,
        string? District,
        string Ward,
        string Street,
        string? Note);

    public sealed record OrderItemDto(
        long ProductId,
        long ProductVariantId,
        string Sku,
        string ProductName,
        string VariantName,
        decimal UnitPrice,
        int Quantity,
        decimal LineTotal);

    // Leaves out who made the change: customers do not see staff IDs.
    public sealed record StatusChangeDto(string Status, string? Note, DateTimeOffset OccurredAt);

    public static class Errors
    {
        public static readonly Error NotFound = new()
        {
            Code = "getting_order.not_found",
            Message = "Order is not found.",
            Type = ErrorType.NotFound
        };
    }

    public interface IQueryService
    {
        Task<Response?> ExecuteAsync(Query query, CancellationToken ct);
    }

    public sealed class Handler(IQueryService queryService) : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            var response = await queryService.ExecuteAsync(query, cancellationToken);

            return response is null
                ? Result<Response>.Failure(Errors.NotFound)
                : Result<Response>.Success(response);
        }
    }
}
