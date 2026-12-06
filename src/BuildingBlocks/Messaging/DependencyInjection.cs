using Vendora.BuildingBlocks.Messaging.Dispatching;
using Vendora.BuildingBlocks.Messaging.TypeRegistry;

namespace Vendora.BuildingBlocks.Messaging;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddIntegrationEventDispatcher()
        {
            return services.AddScoped<IIntegrationEventDispatcher, IntegrationEventDispatcher>();
        }

        public IServiceCollection AddEventTypeRegistry(Action<EventTypeRegistry> configure)
        {
            services.AddSingleton<IEventTypeRegistry>(_ =>
            {
                var registry = new EventTypeRegistry();
                configure.Invoke(registry);

                return registry;
            });
            return services;
        }
    }
}