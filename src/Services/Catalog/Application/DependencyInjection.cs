namespace Vendora.Services.Catalog.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApplicationLayer()
        {
            services.AddTimeProvider();
            services.AddMediatRHandlers();

            return services;
        }
        
        internal IServiceCollection AddTimeProvider()
        {
            return services.AddSingleton(TimeProvider.System);
        }

        internal IServiceCollection AddMediatRHandlers()
        {
            services.AddMediatR(config =>
            {
                config.RegisterServicesFromAssembly(
                    typeof(DependencyInjection).Assembly);
                config.AddOpenBehavior(typeof(RequestLoggingBehavior<,>));
            });

            return services;
        }
    }
}