using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.BuildingBlocks.Messaging.RabbitMq;
using Vendora.Contracts.Messaging;

namespace Vendora.Services.Catalog.Worker;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        // This worker only publishes and cleans outbox messages. It runs no use case, so it leaves out
        // AddApplicationLayer and AddInfrastructureLayer, which would also require image storage.
        public IServiceCollection AddWorkerLayer(IConfiguration configuration)
        {
            services
                .AddSingleton(TimeProvider.System)
                .AddDbContextConnection(configuration);

            services
                .AddRabbitMqMessagePublisher(options => options.Exchange = Exchanges.Events);

            services
                .AddOutboxMessagePublisher<ApplicationDbContext>()
                .AddOutboxMessageCleaner<ApplicationDbContext>();

            return services;
        }
    }
}
