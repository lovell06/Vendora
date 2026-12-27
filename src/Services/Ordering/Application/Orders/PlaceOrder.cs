namespace Vendora.Services.Ordering.Application.Orders;

public static class PlaceOrder
{
    public sealed record Command(Guid UserId, IReadOnlyList<long> ProductVariantIds) : ICommand;

    public sealed class Handler(
        IOrderRepository orderRepository,
        IIntegrationEventOutbox integrationEventOutbox,
        IUnitOfWork unitOfWork,
        CartPricer cartPricer,
        IInventoryServiceClient inventoryServiceClient,
        TimeProvider clock,
        ILogger<Handler> logger) : ICommandHandler<Command>
    {
        public async Task<Result> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var utcNow = clock.GetUtcNow();

            var pricingResult = await cartPricer.PriceAsync(cmd.ProductVariantIds, cancellationToken);
            if (pricingResult.IsFailure)
                return Result.Failure(pricingResult.Error);

            var order = Order.PlaceLegacy(cmd.UserId, pricingResult.Value, utcNow);

            orderRepository.Add(order);

            var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

            try
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);

                var reservedResult = await inventoryServiceClient.ReserveAsync(
                    orderItems: order.Items, 
                    ct: cancellationToken);

                if (reservedResult.IsFailure)
                {
                    var rejectedResult = order.Reject(utcNow);
                    if (rejectedResult.IsFailure)
                        throw new InvalidOperationException(rejectedResult.Error.Message);

                    await unitOfWork.SaveChangesAsync(cancellationToken);

                    return Result.Failure(reservedResult.Error);
                }

                var confirmedResult = order.Confirm(utcNow);
                if (confirmedResult.IsFailure)
                    throw new InvalidOperationException(confirmedResult.Error.Message);

                integrationEventOutbox.Add(new OrderPlacedEvent
                {
                    Id = Guid.CreateVersion7(),
                    OccurredAt = utcNow,
                    OrderId = order.Id,
                    UserId = order.UserId,
                    Items = [.. order.Items.Select(i => i.VariantId)]
                }, utcNow);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
            finally
            {
                await transaction.DisposeAsync();
            }

            logger.LogInformation(
                "Order {OrderId} placed by user {UserId} with {ItemCount} items.",
                order.Id, order.UserId, order.Items.Count);

            return Result.Success();
        }
    }
}
