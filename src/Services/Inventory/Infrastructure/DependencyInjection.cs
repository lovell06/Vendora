using Vendora.BuildingBlocks.Messaging;
using Vendora.Contracts.Messaging;
using Vendora.Services.Inventory.Application.IntegrationEvents;
using Vendora.Services.Inventory.Infrastructure.Queries;
using Vendora.Services.Inventory.Infrastructure.Repositories;

namespace Vendora.Services.Inventory.Infrastructure;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructureLayer(IConfiguration configuration)
        {
            services
                .AddPersistenceServices(configuration)
                .AddQueryServices()
                .AddRepositoryServices();
            
            services
                .AddEventTypeRegistry(registry =>
                {
                    registry.Map(RoutingKeys.Catalog.ProductCreated, typeof(ProductCreatedEvent));
                    registry.Map(RoutingKeys.Catalog.ProductVariantAdded, typeof(ProductVariantAddedEvent));
                    registry.Map(RoutingKeys.Ordering.OrderCancelled, typeof(OrderCancelledEvent));
                    registry.Map(RoutingKeys.Ordering.OrderRejected, typeof(OrderRejectedEvent));
                });
            
            return services;
        }
    }
}
