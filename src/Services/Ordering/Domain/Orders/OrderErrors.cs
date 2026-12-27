namespace Vendora.Services.Ordering.Domain.Orders;

public static class OrderErrors
{
    public static readonly Error EmptyItems = new()
    {
        Code = "order.empty_items",
        Message = "An order must contain at least one item.",
        Type = ErrorType.Validation
    };

    public static readonly Error ShippingAddressInvalid = new()
    {
        Code = "order.shipping_address_invalid",
        Message = "The shipping address misses a required field or has one that is too long.",
        Type = ErrorType.Validation
    };

    public static readonly Error CannotReject = new()
    {
        Code = "order.cannot_reject",
        Message = "The order cannot be rejected in its current status.",
        Type = ErrorType.Conflict
    };

    public static readonly Error CannotConfirm = new()
    {
        Code = "order.cannot_confirm",
        Message = "The order cannot be confirmed in its current status.",
        Type = ErrorType.Conflict
    };

    public static readonly Error CannotPrepare = new()
    {
        Code = "order.cannot_prepare",
        Message = "The order cannot be prepared in its current status.",
        Type = ErrorType.Conflict
    };

    public static readonly Error CannotDelivery = new()
    {
        Code = "order.cannot_delivery",
        Message = "The order cannot be delivered in its current status.",
        Type = ErrorType.Conflict
    };

    public static readonly Error CannotComplete = new()
    {
        Code = "order.cannot_complete",
        Message = "The order cannot be completed in its current status.",
        Type = ErrorType.Conflict
    };

    public static readonly Error CannotCancel = new()
    {
        Code = "order.cannot_cancel",
        Message = "The order cannot be cancelled in its current status.",
        Type = ErrorType.Conflict
    };

    public static readonly Error CancelReasonTooLong = new()
    {
        Code = "order.cancel_reason_too_long",
        Message = $"The reason cannot be longer than {Order.MaxCancelReasonLength} characters.",
        Type = ErrorType.Validation
    };
}
