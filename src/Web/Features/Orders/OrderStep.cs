using Vendora.Web.Gateway;
using Vendora.Web.Localization;

namespace Vendora.Web.Features.Orders;

public enum OrderStepState { Done, Current, Ahead }

/// <param name="At">Null when the order has not come this far.</param>
public sealed record OrderStep(string Name, DateTimeOffset? At, OrderStepState State)
{
    private static readonly string[] CodPath = ["Pending", "Confirmed", "Preparing", "Delivering", "Completed"];
    private static readonly string[] PrepaidPath = ["AwaitingPayment", .. CodPath[1..]];

    /// <summary>
    /// The way of an order from placed to delivered. An order that ended early shows the steps it took and how it ended.
    /// </summary>
    public static IReadOnlyList<OrderStep> Of(OrderDetailDto order)
    {
        // A prepaid order is Pending only for a moment before it waits for the payment: both are the step "placed".
        var path = order.PaymentMethod == "Cod" ? CodPath : PrepaidPath;
        var times = order.History.GroupBy(change => change.Status).ToDictionary(group => group.Key, group => group.Last().OccurredAt);
        times.TryAdd(path[0], order.CreatedAt);

        var position = Array.IndexOf(path, order.Status);
        if (position < 0 && order.Status != "Pending")
        {
            var taken = path.Where(times.ContainsKey).Select(status => new OrderStep(NameOf(status), times[status], OrderStepState.Done));
            return [.. taken, new OrderStep(NameOf(order.Status), times.TryGetValue(order.Status, out var end) ? end : null, OrderStepState.Current)];
        }

        position = Math.Max(position, 0);
        return [.. path.Select((status, index) => new OrderStep(
            NameOf(status),
            index <= position && times.TryGetValue(status, out var at) ? at : null,
            index < position || order.Status == "Completed" ? OrderStepState.Done
                : index == position ? OrderStepState.Current
                : OrderStepState.Ahead))];

        string NameOf(string status) => status switch
        {
            _ when status == path[0] => Text.Get("Placed"),
            "Confirmed" when order.PaymentMethod != "Cod" => Text.Get("Payment received"),
            _ => OrderStatusView.For(status).Name
        };
    }
}
