namespace Vendora.Services.Ordering.Application.Orders;

public static class CompleteOrder
{
    public sealed record Command(long OrderId, Guid ActorId) : ICommand;

    public sealed class Handler(
        IOrderRepository orderRepository,
        IUnitOfWork unitOfWork,
        ILogger<Handler> logger,
        TimeProvider clock) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var order = await orderRepository.GetAsync(cmd.OrderId, cancellationToken);

            if (order is null)
                return Result.Failure(new Error
                {
                    Code = "completing_order.order_not_found",
                    Message = "Order not found",
                    Type = ErrorType.NotFound
                });

            var completeOrderResult = order.Complete(cmd.ActorId, utcNow);

            if (completeOrderResult.IsFailure)
                return Result.Failure(completeOrderResult.Error);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Order {OrderId} is now {Status}.", order.Id, order.Status);

            return Result.Success();
        }
    }
}
