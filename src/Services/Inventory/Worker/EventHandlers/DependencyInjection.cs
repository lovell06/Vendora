namespace Vendora.Services.Inventory.Worker.EventHandlers;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddIntegrationEventHandlers()
        {
            services.AddTransient<
                IIntegrationEventHandler<ProductVariantAddedEvent>, 
                InitializeOnProductCreatedHandler>();

            services.AddTransient<
                IIntegrationEventHandler<OrderCancelledEvent>,
                ReleaseReservationOnOrderCancelledHandler>();

            services.AddTransient<
                IIntegrationEventHandler<OrderRejectedEvent>,
                ReleaseReservationOnOrderRejectedHandler>();
            
            return services;
        }
    }
}
