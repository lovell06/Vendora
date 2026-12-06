using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.BuildingBlocks.Messaging.RabbitMq;
using Vendora.Contracts.Messaging;
using Vendora.Services.Inventory.Worker.EventHandlers;

namespace Vendora.Services.Inventory.Worker;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddWorkerLayer()
        {
            services
                .AddIntegrationEventHandlers()
                .AddIntegrationEventDispatcher();

            services
                .AddInboxMessageWriter<ApplicationDbContext>()
                .AddInboxMessageProcessor<ApplicationDbContext>()
                .AddInboxMessageCleaner<ApplicationDbContext>();

            services
                .AddRabbitMqMessageConsumer(
                    options => options.QueueName = QueueNames.Inventory,
                    options => options.Exchange = Exchanges.Events);
            
            return services;
        }
    }
}