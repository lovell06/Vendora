using Vendora.BuildingBlocks.Messaging;
using Vendora.BuildingBlocks.Messaging.EfCore;
using Vendora.Contracts.Messaging;
using Vendora.Services.Identity.Application.IntegrationEvents;
using Vendora.Services.Identity.Infrastructure.Authentication;
using Vendora.Services.Identity.Infrastructure.Email;
using Vendora.Services.Identity.Infrastructure.Queries;
using Vendora.Services.Identity.Infrastructure.Repositories;

namespace Vendora.Services.Identity.Infrastructure;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructureLayer(IConfiguration configuration)
        {
            services
                .AddAuthenticationServices()
                .AddEmailServices()
                .AddInfrastructureOptions()
                .AddPersistenceServices(configuration)
                .AddQueryServices()
                .AddRedisConnection(configuration)
                .AddRepositoryServices();

            services.AddEventTypeRegistry(registry =>
            {
                registry.Map(RoutingKeys.Identity.CustomerRegistered, typeof(UserRegisteredEvent));
            });

            services.AddIntegrationEventOutbox<ApplicationDbContext>();

            return services;
        }
    }
}