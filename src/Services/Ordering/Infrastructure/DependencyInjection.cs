using Vendora.BuildingBlocks.Messaging;
using Vendora.Contracts.Messaging;
using Vendora.Services.Ordering.Application.IntegrationEvents;
using Vendora.Services.Ordering.Infrastructure.Authentication;
using Vendora.Services.Ordering.Infrastructure.Clients;
using Vendora.Services.Ordering.Infrastructure.Queries;
using Vendora.Services.Ordering.Infrastructure.Repositories;
using Vendora.Services.Ordering.Infrastructure.Shipping;

namespace Vendora.Services.Ordering.Infrastructure;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructureLayer(IConfiguration configuration)
        {
            return services
                .AddAuthenticationServices()
                .AddHttpClientServices(configuration)
                .AddPersistenceServices(configuration)
                .AddQueryServices()
                .AddRepositoryServices()
                .AddShippingFeePolicy()
                .AddEventTypeRegistry(registry =>
                {
                    registry.Map(RoutingKeys.Ordering.OrderPlaced, typeof(OrderPlacedEvent));
                    registry.Map(RoutingKeys.Ordering.OrderConfirmed, typeof(OrderConfirmedEvent));
                    registry.Map(RoutingKeys.Ordering.OrderRejected, typeof(OrderRejectedEvent));
                    registry.Map(RoutingKeys.Ordering.OrderCancelled, typeof(OrderCancelledEvent));
                });
        }
    }
}
