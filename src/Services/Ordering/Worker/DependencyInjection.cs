using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.BuildingBlocks.Messaging.RabbitMq;
using Vendora.Contracts.Messaging;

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
            
            return services;
        }
    }
}