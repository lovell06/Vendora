using Vendora.Web.Components.UI.Branding;
using Vendora.Web.Localization;

namespace Vendora.Web.Features.Orders;

/// <summary>How a customer sees the status of an order.</summary>
public sealed record OrderStatusView(string Name, string Icon, string? TagClass)
{
    public static OrderStatusView For(string status) => status switch
    {
        "Pending" => new(Text.Get("Processing"), AppIcons.Schedule, "tag--warning"),
        "AwaitingPayment" => new(Text.Get("Awaiting payment"), AppIcons.Schedule, "tag--warning"),
        "Rejected" => new(Text.Get("Not placed"), AppIcons.Cancel, "tag--error"),
        "Confirmed" => new(Text.Get("Confirmed"), AppIcons.CheckCircle, "tag--primary"),
        "Preparing" => new(Text.Get("Preparing"), AppIcons.Inventory, "tag--secondary"),
        "Delivering" => new(Text.Get("On the way"), AppIcons.LocalShipping, "tag--primary"),
        "Completed" => new(Text.Get("Delivered"), AppIcons.TaskAlt, "tag--success"),
        "Cancelled" => new(Text.Get("Cancelled"), AppIcons.Cancel, "tag--error"),
        "Returned" => new(Text.Get("Returned"), AppIcons.Undo, "tag--error"),
        _ => new(status, AppIcons.Schedule, null)
    };

    /// <summary>Why an order was rejected or cancelled. The system writes a code; people write a sentence.</summary>
    public static string ExplainReason(string reason) => reason switch
    {
        "inventory_item.insufficient_available_stock" => Text.Get("There was not enough stock left for this order."),
        "placing_order.service_unavailable" => Text.Get("The store could not check its stock at that moment."),
        "placing_order.timed_out" => Text.Get("The order could not be finished in time."),
        _ => reason
    };

    public static string Payment(string method, string status) => $"{(method == "Cod" ? "COD" : "VNPAY")}: " + status switch
    {
        "Unpaid" => Text.Get("not paid"),
        "Paid" => Text.Get("paid"),
        "RefundPending" => Text.Get("refund pending"),
        "Refunded" => Text.Get("refunded"),
        _ => status
    };

    public static string? PaymentTagClass(string status) => status switch
    {
        "Paid" or "Refunded" => "tag--success",
        "RefundPending" => "tag--warning",
        _ => null
    };
}
