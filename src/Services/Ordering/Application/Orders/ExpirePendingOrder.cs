namespace Vendora.Services.Ordering.Application.Orders;

// Closes an order that stayed Pending because placing it never finished.
public static class ExpirePendingOrder
{
    // A code, like every other rejection reason, so that the Web can translate it.
    public const string Reason = "placing_order.timed_out";

    public sealed record Command(long OrderId) : ICommand;

    public sealed class Handler(
        IOrderRepository orderRepository,
        IUnitOfWork unitOfWork,
        IIntegrationEventOutbox integrationEventOutbox,
        TimeProvider clock,
        ILogger<Handler> logger) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

            var order = await orderRepository.TryGetForUpdateAsync(cmd.OrderId, cancellationToken);

            // It may have changed since it was listed, or be in the hands of another Worker.
            if (order is not { Status: OrderStatus.Pending })
                return Result.Success();

            var utcNow = clock.GetUtcNow();
            var rejection = order.Reject(Reason, utcNow);

            if (rejection.IsFailure)
                return rejection;

            // Inventory releases the stock, or closes the order if it never held any.
            integrationEventOutbox.Add(
                new OrderRejectedEvent(Guid.CreateVersion7(), utcNow, order.Id, Reason), utcNow);

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("Order {OrderId} rejected with reason {Reason}.", order.Id, Reason);

            return Result.Success();
        }
    }
}
