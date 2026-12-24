namespace Vendora.Services.Inventory.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApplicationLayer()
        {
            services.AddMediatRHandlers();
            services.AddTimeProvider();
            
            return services;
        }
        internal IServiceCollection AddMediatRHandlers()
        {
            services.AddMediatR(configuration =>
            {
                configuration.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
                configuration.AddOpenBehavior(typeof(RequestLoggingBehavior<,>));
            });

            return services;
        }

        internal IServiceCollection AddTimeProvider()
        {
            return services.AddSingleton(TimeProvider.System);
        }
    }
}