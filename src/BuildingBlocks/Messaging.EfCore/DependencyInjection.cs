using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vendora.BuildingBlocks.Messaging.Abstractions;
using Vendora.BuildingBlocks.Messaging.EfCore.Inbox;
using Vendora.BuildingBlocks.Messaging.EfCore.Outbox;

namespace Vendora.BuildingBlocks.Messaging.EfCore;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddIntegrationEventOutbox<TDbContext>() where TDbContext : DbContext
        {
            services.AddScoped<IIntegrationEventOutbox, IntegrationEventOutbox<TDbContext>>();

            return services;
        }

        public IServiceCollection AddOutboxMessagePublisher<TDbContext>() where TDbContext : DbContext
        {
            services.AddHostedService<OutboxMessagePublisher<TDbContext>>();

            return services;
        }

        public IServiceCollection AddOutboxMessageCleaner<TDbContext>() where TDbContext : DbContext
        {
            services.AddHostedService<OutboxMessageCleaner<TDbContext>>();

            return services;
        }

        public IServiceCollection AddInboxMessageWriter<TDbContext>() where TDbContext : DbContext
        {
            services.AddScoped<IInboxMessageWriter, InboxMessageWriter<TDbContext>>();

            return services;
        }

        public IServiceCollection AddInboxMessageProcessor<TDbContext>() where TDbContext : DbContext
        {
            services.AddHostedService<InboxMessageProcessor<TDbContext>>();

            return services;
        }

        public IServiceCollection AddInboxMessageCleaner<TDbContext>() where TDbContext : DbContext
        {
            services.AddHostedService<InboxMessageCleaner<TDbContext>>();

            return services;
        }
    }
}