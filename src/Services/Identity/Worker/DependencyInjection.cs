using Vendora.BuildingBlocks.Messaging;
using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.BuildingBlocks.Messaging.RabbitMq;
using Vendora.Contracts.Messaging;
using Vendora.Services.Identity.Worker.EventHandlers;

namespace Vendora.Services.Identity.Worker;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddWorkerLayer(IConfiguration configuration)
        {
            services
                .AddIntegrationEventHandlers()
                .AddIntegrationEventDispatcher();
            
            services
                .AddInboxMessageWriter<ApplicationDbContext>();
            
            services
                .AddRabbitMqMessagePublisher(options => options.Exchange = Exchanges.Events)
                .AddRabbitMqMessageConsumer(options => options.QueueName = QueueNames.Identity);

            services
                .AddOutboxMessagePublisher<ApplicationDbContext>()
                .AddInboxMessageProcessor<ApplicationDbContext>();

            services
                .AddOutboxMessageCleaner<ApplicationDbContext>()
                .AddInboxMessageCleaner<ApplicationDbContext>();

            return services;
        }
    }
}