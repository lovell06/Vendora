using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Web.Features.Orders;
using Vendora.Web.Gateway;

namespace Vendora.UnitTests.Web;

public sealed class OrderStepTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 29, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void An_order_on_the_way_shows_what_is_done_and_what_comes_next()
    {
        var steps = OrderStep.Of(Order("Cod", "Pending", "Confirmed", "Preparing", "Delivering"));

        Assert.Equal(
            [OrderStepState.Done, OrderStepState.Done, OrderStepState.Done, OrderStepState.Current, OrderStepState.Ahead],
            steps.Select(step => step.State));
        Assert.Equal([Start, Start.AddHours(1), Start.AddHours(2), Start.AddHours(3), null], steps.Select(step => step.At));
    }

    [Fact]
    public void Nothing_is_left_to_do_when_the_order_is_delivered()
    {
        var steps = OrderStep.Of(Order("Cod", "Pending", "Confirmed", "Preparing", "Delivering", "Completed"));

        Assert.All(steps, step => Assert.Equal(OrderStepState.Done, step.State));
    }

    [Fact]
    public void A_cancelled_order_ends_with_the_cancellation()
    {
        var steps = OrderStep.Of(Order("Cod", "Pending", "Confirmed", "Cancelled"));

        Assert.Equal([OrderStepState.Done, OrderStepState.Done, OrderStepState.Current], steps.Select(step => step.State));
        Assert.Equal(Start.AddHours(2), steps[^1].At);
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Pending", "AwaitingPayment")]
    public void A_prepaid_order_is_placed_until_the_payment_arrives(params string[] history)
    {
        var steps = OrderStep.Of(Order("Vnpay", history));

        Assert.Equal(5, steps.Count);
        Assert.Equal(OrderStepState.Current, steps[0].State);
        Assert.All(steps.Skip(1), step => Assert.Equal(OrderStepState.Ahead, step.State));
    }

    [Fact]
    public void Every_status_is_in_exactly_one_filter() =>
        Assert.Equal(Enum.GetNames<OrderStatus>().Order(), OrderFilter.Groups.SelectMany(group => group.Statuses).Order());

    // One status an hour, the last one is the current one.
    private static OrderDetailDto Order(string paymentMethod, params string[] history) => new(
        1, history[^1], false, null, "VND", 100_000m, 30_000m, 130_000m, paymentMethod, "Unpaid", null, null, Start, null, [],
        [.. history.Select((status, hour) => new OrderStatusChangeDto(status, null, Start.AddHours(hour)))]);
}
