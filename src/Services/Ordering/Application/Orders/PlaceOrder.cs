using Vendora.Services.Ordering.Application.Abstractions.Authentication;

namespace Vendora.Services.Ordering.Application.Orders;

public static class PlaceOrder
{
    public sealed record Command(
        string? IdempotencyKey,
        IReadOnlyList<long> ProductVariantIds,
        Guid ShippingAddressId,
        string? PaymentMethod,
        decimal ExpectedTotal,
        string? Note) : ICommand<Response>;

    public sealed record Response(OrderDto Order, bool Created);

    public sealed record OrderDto(long OrderId, string Status, decimal Total, string PaymentMethod);

    public static class Errors
    {
        public static readonly Error IdempotencyKeyRequired = Error.Validation(
            code: "placing_order.idempotency_key_required",
            message: "A valid Idempotency-Key header is required.");

        public static readonly Error PaymentMethodNotSupported = Error.Validation(
            code: "placing_order.payment_method_not_supported",
            message: "Only cash on delivery is supported.");

        public static readonly Error ShippingAddressNotFound = Error.NotFound(
            code: "placing_order.shipping_address_not_found",
            message: "Shipping address not found.");

        public static readonly Error PriceChanged = Error.Conflict(
            code: "placing_order.price_changed",
            message: "The total has changed. Request a new quote.");
    }

    public sealed class Handler(
        ICurrentUser user,
        IOrderRepository orderRepository,
        IIntegrationEventOutbox integrationEventOutbox,
        IUnitOfWork unitOfWork,
        IIdentityServiceClient identityServiceClient,
        CartPricer cartPricer,
        IInventoryServiceClient inventoryServiceClient,
        TimeProvider clock,
        ILogger<Handler> logger) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var key = cmd.IdempotencyKey;
            if (string.IsNullOrWhiteSpace(key) || key.Length > Order.MaxIdempotencyKeyLength ||
                key.StartsWith(Order.LegacyIdempotencyKeyPrefix, StringComparison.Ordinal))
                return Result<Response>.Failure(Errors.IdempotencyKeyRequired);

            var userId = user.UserId;
            var existing = await orderRepository.GetByIdempotencyKeyAsync(userId, key, cancellationToken);
            if (existing is not null)
                return Success(existing, created: false);

            if (!string.Equals(cmd.PaymentMethod, nameof(PaymentMethod.Cod), StringComparison.OrdinalIgnoreCase))
                return Result<Response>.Failure(Errors.PaymentMethodNotSupported);

            var address = await GetShippingAddressAsync(cmd, cancellationToken);
            if (address.IsFailure)
                return Result<Response>.Failure(address.Error);

            var pricing = await cartPricer.PriceAsync(cmd.ProductVariantIds, cancellationToken);
            if (pricing.IsFailure)
                return Result<Response>.Failure(pricing.Error);

            if (cmd.ExpectedTotal != pricing.Value.Total)
                return Result<Response>.Failure(Errors.PriceChanged);

            var order = Order.Place(
                userId, user.Email, address.Value, PaymentMethod.Cod, key, pricing.Value, clock.GetUtcNow());

            if (!await orderRepository.TryInsertAsync(order, cancellationToken))
            {
                existing = await orderRepository.GetByIdempotencyKeyAsync(userId, key, cancellationToken)
                           ?? throw new InvalidOperationException("The order with the duplicate key was not found.");
                return Success(existing, created: false);
            }

            // Pending is committed. Finish even if the customer disconnects.
            return await ReserveAndFinishAsync(order);
        }

        private async Task<Result<ShippingAddress>> GetShippingAddressAsync(Command cmd, CancellationToken ct)
        {
            var result = await identityServiceClient.GetAddressAsync(cmd.ShippingAddressId, ct);
            if (result.IsFailure)
                return Result<ShippingAddress>.Failure(result.Error.Code == "address.not_found"
                    ? Errors.ShippingAddressNotFound
                    : result.Error);

            var address = result.Value;
            return ShippingAddress.Create(
                address.RecipientName, address.PhoneNumber, address.Province, address.District, address.Ward,
                address.Street, string.IsNullOrWhiteSpace(cmd.Note) ? address.Note : cmd.Note);
        }

        private async Task<Result<Response>> ReserveAndFinishAsync(Order order)
        {
            var reservation = await inventoryServiceClient.ReserveAsync(order.Id, order.Items, CancellationToken.None);
            var now = clock.GetUtcNow();
            var change = reservation.IsSuccess ? order.Confirm(now) : order.Reject(reservation.Error.Code, now);
            if (change.IsFailure)
                throw new InvalidOperationException(change.Error.Message);

            if (reservation.IsSuccess)
            {
                integrationEventOutbox.Add(new OrderPlacedEvent
                {
                    Id = Guid.CreateVersion7(),
                    OccurredAt = now,
                    OrderId = order.Id,
                    UserId = order.UserId,
                    Items = [.. order.Items.Select(i => i.VariantId)]
                }, now);
                integrationEventOutbox.Add(new OrderConfirmedEvent(Guid.CreateVersion7(), now, order.Id), now);
            }
            else
            {
                integrationEventOutbox.Add(new OrderRejectedEvent(Guid.CreateVersion7(), now, order.Id, reservation.Error.Code), now);
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await unitOfWork.SaveChangesAsync(timeout.Token);

            if (reservation.IsFailure)
            {
                logger.LogInformation("Order {OrderId} rejected with reason {Reason}.", order.Id, reservation.Error.Code);
                return Result<Response>.Failure(reservation.Error);
            }

            logger.LogInformation("Order {OrderId} placed by user {UserId} with {ItemCount} items.",
                order.Id, order.UserId, order.Items.Count);
            return Success(order, created: true);
        }

        private static Result<Response> Success(Order order, bool created) =>
            Result<Response>.Success(new Response(
                new OrderDto(order.Id, order.Status.ToString(), order.Total, order.PaymentMethod.ToString()), created));
    }
}
