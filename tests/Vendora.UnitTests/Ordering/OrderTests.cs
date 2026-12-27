using Vendora.BuildingBlocks.Results;
using Vendora.Services.Ordering.Domain.Orders;

namespace Vendora.UnitTests.Ordering;

public sealed class OrderTests
{
    private static readonly Guid Customer = Guid.NewGuid();
    private static readonly Guid Staff = Guid.NewGuid();
    private static readonly DateTimeOffset PlacedAt = new(2026, 12, 27, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = PlacedAt.AddHours(1);

    private static readonly (OrderStatus From, OrderStatus To)[] Arrows =
    [
        (OrderStatus.Pending, OrderStatus.Confirmed),
        (OrderStatus.Pending, OrderStatus.AwaitingPayment),
        (OrderStatus.Pending, OrderStatus.Rejected),
        (OrderStatus.AwaitingPayment, OrderStatus.Confirmed),
        (OrderStatus.AwaitingPayment, OrderStatus.Cancelled),
        (OrderStatus.Confirmed, OrderStatus.Preparing),
        (OrderStatus.Confirmed, OrderStatus.Cancelled),
        (OrderStatus.Preparing, OrderStatus.Delivering),
        (OrderStatus.Preparing, OrderStatus.Cancelled),
        (OrderStatus.Delivering, OrderStatus.Completed),
        (OrderStatus.Delivering, OrderStatus.Returned)
    ];

    private static readonly (OrderStatus To, string Error, Func<Order, Result> Change, Guid? Actor)[] Actions =
    [
        (OrderStatus.Confirmed, "order.cannot_confirm", order => order.Confirm(Later), null),
        (OrderStatus.Rejected, "order.cannot_reject", order => order.Reject("placing_order.service_unavailable", Later), null),
        (OrderStatus.Preparing, "order.cannot_prepare", order => order.Prepare(Staff, Later), Staff),
        (OrderStatus.Delivering, "order.cannot_delivery", order => order.Deliver(Staff, Later), Staff),
        (OrderStatus.Completed, "order.cannot_complete", order => order.Complete(Staff, Later), Staff),
        (OrderStatus.Cancelled, "order.cannot_cancel", order => order.CancelByCustomer("Đổi ý", Later), Customer)
    ];

    [Fact]
    public void Only_the_changes_in_the_specification_are_allowed()
    {
        var statuses = Enum.GetValues<OrderStatus>();

        var allowed = from source in statuses
                      from target in statuses
                      where source.CanChangeTo(target)
                      select (source, target);

        Assert.Equal(Arrows.Order(), allowed.Order());
    }

    [Fact]
    public void Every_change_leaves_one_line_and_a_refused_one_leaves_the_order_as_it_was()
    {
        foreach (var from in Enum.GetValues<OrderStatus>())
        foreach (var (to, error, change, actor) in Actions)
        {
            var order = OrderIn(from);

            var result = change(order);

            // Only the store may cancel an order that is being prepared.
            if (Arrows.Contains((from, to)) && (from, to) != (OrderStatus.Preparing, OrderStatus.Cancelled))
            {
                Assert.True(result.IsSuccess, $"{from} to {to}");
                Assert.Equal((to, Later), (order.Status, order.UpdatedAt));
                Assert.Equal(2, order.StatusHistory.Count);
                var line = order.StatusHistory[1];
                Assert.Equal((from, to, actor, Later), (line.FromStatus, line.ToStatus, line.ActorId, line.OccurredAt));
            }
            else
            {
                Assert.Equal(error, result.Error.Code);
                Assert.Equal((from, null), (order.Status, order.UpdatedAt));
                Assert.Single(order.StatusHistory);
                Assert.Equal((PaymentStatus.Unpaid, null), (order.PaymentStatus, order.PaidAt));
            }
        }
    }

    [Fact]
    public void New_order_keeps_a_copy_of_everything_and_starts_its_history()
    {
        var order = Place(PaymentMethod.Vnpay, shippingFee: 30_000, Item(2, 100_000), Item(1, 50_000));

        Assert.Equal((250_000m, 30_000m, 280_000m), (order.Subtotal, order.ShippingFee, order.Total));
        Assert.Equal(("lan@example.test", "Lan", "key-1"), (order.CustomerEmail, order.ShippingAddress!.RecipientName, order.IdempotencyKey));
        Assert.Equal((PaymentMethod.Vnpay, PaymentStatus.Unpaid), (order.PaymentMethod, order.PaymentStatus));

        var line = Assert.Single(order.StatusHistory);
        Assert.Equal((null, OrderStatus.Pending, Customer, PlacedAt), (line.FromStatus, line.ToStatus, line.ActorId, line.OccurredAt));
    }

    [Theory]
    [InlineData(PaymentMethod.Cod, PaymentStatus.Paid)]
    [InlineData(PaymentMethod.Vnpay, PaymentStatus.Unpaid)]
    public void Completing_an_order_means_only_cash_was_paid(PaymentMethod method, PaymentStatus expected)
    {
        var order = Place(method, shippingFee: 0, Item(1, 1));
        order.Confirm(Later);
        order.Prepare(Staff, Later);
        order.Deliver(Staff, Later);

        order.Complete(Staff, Later);

        Assert.Equal(expected, order.PaymentStatus);
        Assert.Equal(expected is PaymentStatus.Paid ? Later : null, order.PaidAt);
    }

    [Fact]
    public void New_order_must_have_an_email_an_address_and_a_key()
    {
        var address = Address().Value;
        var pricing = Pricing(0, Item(1, 1));

        Assert.ThrowsAny<ArgumentException>(() => Order.Place(Customer, " ", address, PaymentMethod.Cod, "key", pricing, PlacedAt));
        Assert.ThrowsAny<ArgumentException>(() => Order.Place(Customer, "a@b.c", null!, PaymentMethod.Cod, "key", pricing, PlacedAt));
        Assert.ThrowsAny<ArgumentException>(() => Order.Place(Customer, "a@b.c", address, PaymentMethod.Cod, "", pricing, PlacedAt));
    }

    [Fact]
    public void Address_needs_every_field_but_district_and_note()
    {
        Assert.True(Address(district: null, note: null).IsSuccess);
        Assert.True(Address(street: new string('a', ShippingAddress.MaxStreetLength)).IsSuccess);

        Result<ShippingAddress>[] refused =
        [
            Address(recipientName: null), Address(phoneNumber: " "), Address(province: ""), Address(ward: null), Address(street: null),
            Address(street: new string('a', ShippingAddress.MaxStreetLength + 1)),
            Address(district: new string('a', ShippingAddress.MaxPlaceNameLength + 1)),
            Address(note: new string('a', ShippingAddress.MaxNoteLength + 1))
        ];

        Assert.All(refused, result => Assert.Equal("order.shipping_address_invalid", result.Error.Code));
    }

    [Theory]
    [InlineData("inventory_item.insufficient_available_stock")]
    [InlineData("placing_order.service_unavailable")]
    public void Rejection_records_the_reason_only_on_the_new_history_line(string reason)
    {
        var order = Place(PaymentMethod.Cod, shippingFee: 30_000, Item(2, 100));

        Assert.True(order.Reject(reason, Later).IsSuccess);

        Assert.Equal(OrderStatus.Rejected, order.Status);
        Assert.Equal((200m, 30_000m, 30_200m), (order.Subtotal, order.ShippingFee, order.Total));
        Assert.Null(order.StatusHistory[0].Note);
        var rejection = order.StatusHistory[1];
        Assert.Equal((reason, Later, null), (rejection.Note, rejection.OccurredAt, rejection.ActorId));
    }

    [Theory]
    [InlineData("  Đổi ý  ", "Đổi ý")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Cancelling_keeps_the_reason_when_the_customer_gives_one(string? reason, string? kept)
    {
        var order = OrderIn(OrderStatus.Confirmed);

        Assert.True(order.CancelByCustomer(reason, Later).IsSuccess);

        Assert.Equal((kept, kept), (order.CancelReason, order.StatusHistory[1].Note));
    }

    [Fact]
    public void Reason_that_is_too_long_does_not_cancel_the_order()
    {
        var order = OrderIn(OrderStatus.Confirmed);

        var result = order.CancelByCustomer(new string('a', Order.MaxCancelReasonLength + 1), Later);

        Assert.Equal("order.cancel_reason_too_long", result.Error.Code);
        Assert.Equal((OrderStatus.Confirmed, null), (order.Status, order.CancelReason));
        Assert.Single(order.StatusHistory);
        Assert.True(order.CancelByCustomer(new string('a', Order.MaxCancelReasonLength), Later).IsSuccess);
    }

    private static Order OrderIn(OrderStatus status)
    {
        var order = Place(PaymentMethod.Cod, shippingFee: 0, Item(1, 1));

        // Some statuses cannot be reached through the domain yet.
        typeof(Order).GetProperty(nameof(Order.Status))!.SetValue(order, status);

        return order;
    }

    private static Order Place(PaymentMethod method, decimal shippingFee, params List<OrderItem> items) =>
        Order.Place(Customer, "lan@example.test", Address().Value, method, "key-1", Pricing(shippingFee, [.. items]), PlacedAt);

    private static OrderPricing Pricing(decimal shippingFee, params OrderItem[] items) =>
        OrderPricing.Calculate(items, new ShippingFeePolicy(shippingFee, freeThreshold: decimal.MaxValue)).Value;

    private static OrderItem Item(int quantity, decimal price) =>
        OrderItem.Create(1, 2, "SKU", "Phone", "Black", quantity, price).Value;

    private static Result<ShippingAddress> Address(
        string? recipientName = "Lan", string? phoneNumber = "0901234567", string? province = "Đà Nẵng",
        string? district = "Hải Châu", string? ward = "Hải Châu 1", string? street = "2 Bạch Đằng", string? note = "Gọi trước") =>
        ShippingAddress.Create(recipientName, phoneNumber, province, district, ward, street, note);
}
