using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Vendora.BuildingBlocks.Cqrs;
using Vendora.BuildingBlocks.Results;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Ordering.Application;
using Vendora.Services.Ordering.Application.Abstractions.Clients;
using Vendora.Services.Ordering.Application.Orders;
using Vendora.Services.Ordering.Domain.Orders;
using Vendora.Services.Ordering.Infrastructure;
using Vendora.Services.Ordering.Infrastructure.Persistence;

namespace Vendora.IntegrationTests.Ordering;

public sealed class OrderLifecycleTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly Guid Customer = Guid.NewGuid();
    private static readonly Guid Staff = Guid.NewGuid();

    private ServiceProvider _services = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:Postgres"] = await postgres.CreateDatabaseAsync(Ct),
            ["Services:Catalog:BaseAddress"] = "http://localhost",
            ["Services:Inventory:BaseAddress"] = "http://localhost",
            ["Services:Cart:BaseAddress"] = "http://localhost",
            ["Shipping:FlatFee"] = "30000",
            ["Shipping:FreeThreshold"] = "500000"
        };

        _services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddLogging()
            .AddApplicationLayer()
            .AddInfrastructureLayer(configuration)
            .AddScoped<ICartServiceClient, OtherServices>()
            .AddScoped<ICatalogServiceClient, OtherServices>()
            .AddScoped<IInventoryServiceClient, OtherServices>()
            .BuildServiceProvider(validateScopes: true);

        await WithDatabaseAsync(context => context.Database.MigrateAsync(Ct));
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    [Fact]
    public async Task Order_from_the_current_checkout_goes_through_every_step_with_one_line_each()
    {
        Assert.True((await SendAsync(new PlaceOrder.Command(Customer, [7]))).IsSuccess);
        var id = (await ReadOrderAsync()).Id;

        Assert.True((await SendAsync(new PrepareOrder.Command(id, Staff))).IsSuccess);
        Assert.Equal("order.cannot_prepare", (await SendAsync(new PrepareOrder.Command(id, Staff))).Error.Code);
        Assert.True((await SendAsync(new DeliverOrder.Command(id, Staff))).IsSuccess);
        Assert.Equal("order.cannot_cancel", (await SendAsync(new CancelOrder.Command(Customer, id))).Error.Code);
        Assert.True((await SendAsync(new CompleteOrder.Command(id, Staff))).IsSuccess);

        var order = await ReadOrderAsync();
        Assert.Equal((OrderStatus.Completed, PaymentStatus.Paid), (order.Status, order.PaymentStatus));
        Assert.Equal((300m, 0m, 300m), (order.Subtotal, order.ShippingFee, order.Total));
        Assert.NotNull(order.PaidAt);
        Assert.Null(order.ShippingAddress);
        Assert.Equal<(OrderStatus?, OrderStatus, Guid?)>(
            [
                (null, OrderStatus.Pending, Customer),
                (OrderStatus.Pending, OrderStatus.Confirmed, null),
                (OrderStatus.Confirmed, OrderStatus.Preparing, Staff),
                (OrderStatus.Preparing, OrderStatus.Delivering, Staff),
                (OrderStatus.Delivering, OrderStatus.Completed, Staff)
            ],
            order.StatusHistory.OrderBy(line => line.Id).Select(line => (line.FromStatus, line.ToStatus, line.ActorId)));

        await using var scope = _services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        Assert.Equal(300m, (await sender.Send(new GetOrder.Query(Customer, id), Ct)).Value.Order.TotalAmount);
        Assert.Equal(300m, Assert.Single((await sender.Send(new ListOrders.Query(Customer, 1, 10), Ct)).Value.Items).TotalAmount);
    }

    [Fact]
    public async Task Two_people_changing_an_order_at_once_leave_one_line()
    {
        Assert.True((await SendAsync(new PlaceOrder.Command(Customer, [7]))).IsSuccess);
        var id = (await ReadOrderAsync()).Id;

        await WithDatabaseAsync(async first =>
        {
            var seenByStaff = await first.Orders.SingleAsync(o => o.Id == id, Ct);
            Assert.True((await SendAsync(new CancelOrder.Command(Customer, id))).IsSuccess);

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

    private static Order NewOrder(Guid userId, string key) => Order.Place(
        userId, "lan@example.test",
        ShippingAddress.Create("Lan", "0901234567", "Đà Nẵng", null, "Hải Châu", "2 Bạch Đằng", null).Value,
        PaymentMethod.Vnpay, key,
        OrderPricing.Calculate(
            [OrderItem.Create(1, 7, "SKU", "Phone", "Black", 2, 100_000).Value], new ShippingFeePolicy(30_000, 500_000)).Value,
        DateTimeOffset.UnixEpoch);

    private async Task<Result> SendAsync(ICommand command)
    {
        await using var scope = _services.CreateAsyncScope();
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
        await using var scope = _services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    // Three units of variant 7 at 100 each, always in stock.
    private sealed class OtherServices : ICartServiceClient, ICatalogServiceClient, IInventoryServiceClient
    {
        public Task<Result<SelectedItemsResponse>> GetSelectedItems(IReadOnlyList<long> productVariantIds, CancellationToken ct) =>
            Task.FromResult(Result<SelectedItemsResponse>.Success(new SelectedItemsResponse
            {
                Items = [.. productVariantIds.Select(id => new CartItemDto { ProductVariantId = id, Quantity = 3 })]
            }));

        public Task<Result<ProductsInfoResponse>> GetProductVariantsInfoAsync(IReadOnlyList<long> productVariantIds, CancellationToken ct) =>
            Task.FromResult(Result<ProductsInfoResponse>.Success(new ProductsInfoResponse
            {
                ProductVariants =
                [
                    .. productVariantIds.Select(id => new ProductVariantDto
                    {
                        ProductId = 1, VariantId = id, Sku = "SKU", ProductName = "Phone", VariantName = "Black",
                        Price = 100, Currency = "VND", IsPurchasable = true
                    })
                ]
            }));

        public Task<Result> ReserveAsync(IReadOnlyList<OrderItem> orderItems, CancellationToken ct) =>
            Task.FromResult(Result.Success());
    }
}
