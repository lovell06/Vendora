using Vendora.BuildingBlocks.Messaging;
using Vendora.Contracts.Messaging;
using Vendora.Services.Cart.Application.IntegrationEvents;
using Vendora.Services.Cart.Infrastructure.Authentication;
using Vendora.Services.Cart.Infrastructure.Clients;
using Vendora.Services.Cart.Infrastructure.Queries;
using Vendora.Services.Cart.Infrastructure.Repositories;

namespace Vendora.Services.Cart.Infrastructure;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructureLayer(IConfiguration configuration)
        {
            services.AddCurrentUserService();
            services.AddHttpCatalogServiceClient(configuration);
            services.AddPersistenceServices(configuration);
            services.AddQueryServices();
            services.AddRepositoryServices();
            
            services.AddEventTypeRegistry(registry =>
            {
                registry.Map(RoutingKeys.Identity.CustomerRegistered, typeof(UserRegisteredEvent));
                registry.Map(RoutingKeys.Ordering.OrderPlaced, typeof(OrderPlacedEvent));
            });

            return services;
        }
    }
}