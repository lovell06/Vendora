namespace Vendora.Web.Gateway;

// Response shapes of the Ordering API, as exposed through the API Gateway.

public sealed record QuoteDto(
    IReadOnlyList<OrderItemDto> Items, decimal Subtotal, decimal ShippingFee, decimal FreeShippingThreshold,
    decimal Total, string Currency);

public sealed record OrderItemDto(
    long ProductId, long ProductVariantId, string Sku, string ProductName, string VariantName,
    decimal UnitPrice, int Quantity, decimal LineTotal);

/// <param name="ExpectedTotal">The total the customer saw. The server refuses the order when the total is another one now.</param>
public sealed record OrderInput(
    IReadOnlyList<long> ProductVariantIds, Guid ShippingAddressId, string PaymentMethod, decimal ExpectedTotal, string? Note);

public sealed record PlacedOrderDto(long OrderId, string Status, decimal Total, string PaymentMethod);

public sealed record OrderListDto(IReadOnlyList<OrderSummaryDto> Items, int Page, int Size, int TotalCount);

public sealed record OrderSummaryDto(
    long Id, string Status, string Currency, decimal Total, DateTimeOffset CreatedAt, OrderFirstItemDto FirstItem, int ItemCount);

public sealed record OrderFirstItemDto(long ProductId, long ProductVariantId, string ProductName, string VariantName);

public sealed record OrderDetailResponse(OrderDetailDto Order);

public sealed record OrderDetailDto(
    long Id, string Status, bool CanCancel, string? CancelReason, string Currency,
    decimal Subtotal, decimal ShippingFee, decimal Total, string PaymentMethod, string PaymentStatus,
    string? Carrier, string? TrackingCode, DateTimeOffset CreatedAt, OrderAddressDto? ShippingAddress,
    IReadOnlyList<OrderItemDto> Items, IReadOnlyList<OrderStatusChangeDto> History);

public sealed record OrderAddressDto(
    string RecipientName, string PhoneNumber, string Province, string? District, string Ward, string Street, string? Note);

public sealed record OrderStatusChangeDto(string Status, string? Note, DateTimeOffset OccurredAt);
