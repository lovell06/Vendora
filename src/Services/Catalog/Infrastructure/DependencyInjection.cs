using Vendora.BuildingBlocks.Messaging;
using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.Contracts.Messaging;
using Vendora.Services.Catalog.Application.IntegrationEvents;
using Vendora.Services.Catalog.Infrastructure.Authentication;
using Vendora.Services.Catalog.Infrastructure.Clients;
using Vendora.Services.Catalog.Infrastructure.Queries;
using Vendora.Services.Catalog.Infrastructure.Repositories;
using Vendora.Services.Catalog.Infrastructure.Storage;

namespace Vendora.Services.Catalog.Infrastructure;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructureLayer(IConfiguration configuration)
        {
            services.AddCurrentUserService()
                .AddServiceClients(configuration)
                .AddPersistenceServices(configuration)
                .AddQueryServices()
                .AddRepositoryServices()
                .AddStorageServices(configuration);

            services.AddEventTypeRegistry(registry =>
            {
                registry.Map(RoutingKeys.Catalog.ProductCreated, typeof(ProductCreatedEvent));
                registry.Map(RoutingKeys.Catalog.ProductVariantAdded, typeof(ProductVariantAddedEvent));
            });

            services.AddIntegrationEventOutbox<ApplicationDbContext>();
            
            return services;
        }
    }
}