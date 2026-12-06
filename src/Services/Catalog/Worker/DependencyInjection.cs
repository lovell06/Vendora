using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.BuildingBlocks.Messaging.RabbitMq;
using Vendora.Contracts.Messaging;

namespace Vendora.Services.Catalog.Worker;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddWorkerLayer(IConfiguration configuration)
        {
            services.AddRabbitMqMessagePublisher(options => options.Exchange = Exchanges.Events);
            services.AddOutboxMessagePublisher<ApplicationDbContext>();
            
            return services;
        }
    }
}