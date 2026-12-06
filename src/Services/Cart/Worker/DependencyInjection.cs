using Vendora.BuildingBlocks.Messaging;
using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.BuildingBlocks.Messaging.RabbitMq;
using Vendora.Contracts.Messaging;
using Vendora.Services.Cart.Infrastructure.Persistence;
using Vendora.Services.Cart.Worker.EventHandlers;

namespace Vendora.Services.Cart.Worker;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddWorkerLayer(IConfiguration configuration)
        {
            services
                .AddIntegrationEventHandlers()
                .AddIntegrationEventDispatcher()
                .AddRabbitMqMessageConsumer(
                    consumerConfigure: options => options.QueueName = QueueNames.Cart,
                    configure: options => options.Exchange = Exchanges.Events)
                .AddInboxMessageWriter<ApplicationDbContext>()
                .AddInboxMessageProcessor<ApplicationDbContext>()
                .AddInboxMessageCleaner<ApplicationDbContext>();

            return services;
        }
    }
}