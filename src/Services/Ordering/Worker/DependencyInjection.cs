using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.BuildingBlocks.Messaging.RabbitMq;
using Vendora.Contracts.Messaging;
using Vendora.Services.Ordering.Worker.OrderExpiry;

namespace Vendora.Services.Ordering.Worker;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddWorkerLayer()
        {
            services
                .AddOutboxMessagePublisher<ApplicationDbContext>()
                .AddOutboxMessageCleaner<ApplicationDbContext>();

            services
                .AddRabbitMqMessagePublisher(options => options.Exchange = Exchanges.Events);

            return services.AddOrderExpiry();
        }

        private IServiceCollection AddOrderExpiry()
        {
            services.AddOptions<OrderExpiryOptions>()
                .BindConfiguration(OrderExpiryOptions.SectionName)
                .Validate(
                    options => options.PendingAfter >= OrderExpiryOptions.MinPendingAfter,
                    $"OrderExpiry:PendingAfter must be set, to {OrderExpiryOptions.MinPendingAfter} or more.")
                .ValidateOnStart();

            return services.AddHostedService<ExpireOrdersService>();
        }
    }
}