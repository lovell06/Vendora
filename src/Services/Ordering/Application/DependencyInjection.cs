namespace Vendora.Services.Ordering.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApplicationLayer()
        {
            return services
                .AddMediatRHandlers()
                .AddTimeProvider();
        }
        
        internal IServiceCollection AddMediatRHandlers()
        {        
            services.AddMediatR(config =>
            {
                config.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            });

            return services;
        }

        internal IServiceCollection AddTimeProvider()
        {
            return services.AddSingleton(TimeProvider.System);
        }
    }
}
