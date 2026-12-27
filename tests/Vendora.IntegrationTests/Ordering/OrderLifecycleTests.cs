using System.Net;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Vendora.BuildingBlocks.Cqrs;
using Vendora.BuildingBlocks.Results;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Ordering.Application.Orders;
using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Services.Ordering.Infrastructure.Persistence;
using Vendora.Services.Ordering.Infrastructure.Repositories;
using static Vendora.IntegrationTests.Ordering.OrderingApi;

namespace Vendora.IntegrationTests.Ordering;

public sealed class OrderLifecycleTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly Guid Staff = Guid.NewGuid();

    private readonly OrderingApi _api = new();

    public async ValueTask InitializeAsync()
    {
        await _api.StartAsync(await postgres.CreateDatabaseAsync(Ct));
        _api.Add(variantId: 7, quantity: 3, price: 100);
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Cod_order_goes_through_every_step_with_one_line_each()
    {
        Assert.Equal(HttpStatusCode.Created, (await _api.PlaceAsync([7], 30_300)).StatusCode);
        var id = (await ReadOrderAsync()).Id;

        Assert.True((await SendAsync(new PrepareOrder.Command(id, Staff))).IsSuccess);
        Assert.Equal("order.cannot_prepare", (await SendAsync(new PrepareOrder.Command(id, Staff))).Error.Code);
        Assert.True((await SendAsync(new DeliverOrder.Command(id, Staff))).IsSuccess);
        Assert.Equal("order.cannot_cancel", (await SendAsync(new CancelOrder.Command(Customer, id, null))).Error.Code);
        Assert.True((await SendAsync(new CompleteOrder.Command(id, Staff))).IsSuccess);

        var order = await ReadOrderAsync();
        Assert.Equal((OrderStatus.Completed, PaymentStatus.Paid), (order.Status, order.PaymentStatus));
        Assert.Equal((300m, 30_000m, 30_300m), (order.Subtotal, order.ShippingFee, order.Total));
        Assert.NotNull(order.PaidAt);
        Assert.Equal("Lan", order.ShippingAddress!.RecipientName);
        Assert.Equal<(OrderStatus?, OrderStatus, Guid?)>(
            [
                (null, OrderStatus.Pending, Customer),
                (OrderStatus.Pending, OrderStatus.Confirmed, null),
                (OrderStatus.Confirmed, OrderStatus.Preparing, Staff),
                (OrderStatus.Preparing, OrderStatus.Delivering, Staff),
                (OrderStatus.Delivering, OrderStatus.Completed, Staff)
            ],
            order.StatusHistory.OrderBy(line => line.Id).Select(line => (line.FromStatus, line.ToStatus, line.ActorId)));

        await using var scope = _api.Services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        Assert.Equal(30_300m, (await sender.Send(new GetOrder.Query(Customer, id), Ct)).Value.Order.TotalAmount);
        Assert.Equal(30_300m, Assert.Single((await sender.Send(new ListOrders.Query(Customer, 1, 10), Ct)).Value.Items).TotalAmount);
    }

    [Fact]
    public async Task Two_people_changing_an_order_at_once_leave_one_line()
    {
        Assert.Equal(HttpStatusCode.Created, (await _api.PlaceAsync([7], 30_300)).StatusCode);
        var id = (await ReadOrderAsync()).Id;

        await WithDatabaseAsync(async first =>
        {
            var seenByStaff = await first.Orders.SingleAsync(o => o.Id == id, Ct);
            Assert.True((await SendAsync(new CancelOrder.Command(Customer, id, null))).IsSuccess);

            Assert.True(seenByStaff.Prepare(Staff, DateTimeOffset.UtcNow).IsSuccess);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => first.SaveChangesAsync(Ct));
        });

        var order = await ReadOrderAsync();
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(3, order.StatusHistory.Count);
    }

    [Fact]
    public async Task Order_with_an_address_is_read_back_as_it_was_placed_and_its_key_works_once_per_customer()
    {
        var order = NewOrder(Customer, "key-1");
        await WithDatabaseAsync(context =>
        {
            context.AddRange(order, NewOrder(Guid.NewGuid(), "key-1"), NewOrder(Customer, "key-2"));
            return context.SaveChangesAsync(Ct);
        });

        var replay = await ReadAsync(await _api.PlaceAsync([], 0, key: "key-1"), HttpStatusCode.OK);
        Assert.Equal(order.Id, replay.GetProperty("orderId").GetInt64());
        Assert.Equal("Pending", replay.GetProperty("status").GetString());
        Assert.Equal("Vnpay", replay.GetProperty("paymentMethod").GetString());
        Assert.Empty(_api.Calls);

        await WithDatabaseAsync(async context =>
        {
            var saved = await context.Orders.SingleAsync(o => o.Id == order.Id, Ct);
            Assert.Equal(order.ShippingAddress, saved.ShippingAddress);
            Assert.Equal(("lan@example.test", 230_000m), (saved.CustomerEmail, saved.Total));

            context.Add(NewOrder(Customer, "key-1"));
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));
            Assert.Equal("IX_orders_user_id_idempotency_key", Assert.IsType<PostgresException>(exception.InnerException).ConstraintName);
        });
    }

    [Fact]
    public async Task Only_a_duplicate_customer_key_is_treated_as_a_replay()
    {
        await WithDatabaseAsync(async context =>
        {
            var repository = new EfCoreOrderRepository(context);
            var first = NewOrder(Customer, "first");
            Assert.True(await repository.TryInsertAsync(first, Ct));
            context.ChangeTracker.Clear();

            Assert.False(await repository.TryInsertAsync(NewOrder(Customer, "first"), Ct));
            Assert.Empty(context.ChangeTracker.Entries());
            Assert.Equal(first.Id, (await repository.GetByIdempotencyKeyAsync(Customer, "first", Ct))!.Id);

            var differentKey = NewOrder(Customer, "second");
            context.Entry(differentKey).Property(o => o.Id).CurrentValue = first.Id;
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => repository.TryInsertAsync(differentKey, Ct));
            Assert.Equal("PK_orders", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
        });
    }

    private static Order NewOrder(Guid userId, string key) => Order.Place(
        userId, "lan@example.test",
        ShippingAddress.Create("Lan", "0901234567", "Đà Nẵng", null, "Hải Châu", "2 Bạch Đằng", null).Value,
        PaymentMethod.Vnpay, key,
        OrderPricing.Calculate(
            [OrderItem.Create(1, 7, "SKU", "Phone", "Black", 2, 100_000).Value], new ShippingFeePolicy(30_000, 500_000)).Value,
        DateTimeOffset.UnixEpoch);

    private async Task<Result> SendAsync(ICommand command)
    {
        await using var scope = _api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, Ct);
    }

    private async Task<Order> ReadOrderAsync()
    {
        Order order = null!;
        await WithDatabaseAsync(async context =>
            order = await context.Orders.AsNoTracking().Include(o => o.StatusHistory).SingleAsync(Ct));
        return order;
    }

    private async Task WithDatabaseAsync(Func<ApplicationDbContext, Task> action)
    {
        await using var scope = _api.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }
}
