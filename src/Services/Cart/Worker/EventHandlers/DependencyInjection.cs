using Vendora.Services.Cart.Application.IntegrationEvents;

namespace Vendora.Services.Cart.Worker.EventHandlers;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddIntegrationEventHandlers()
        {
            services.AddTransient<
                IIntegrationEventHandler<UserRegisteredEvent>,
                InitializeCartOnUserRegisteredHandler>();

            services.AddTransient<
                IIntegrationEventHandler<OrderPlacedEvent>,
                RemoveCartItemsOnOrderPlacedHandler>();
            
            return services;
        }
    }
}