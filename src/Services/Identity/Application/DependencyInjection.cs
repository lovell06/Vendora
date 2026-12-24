namespace Vendora.Services.Identity.Application;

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
        
        internal IServiceCollection AddTimeProvider()
        {
            return services.AddSingleton(TimeProvider.System);
        }

        internal IServiceCollection AddMediatRHandlers()
        {
            services.AddMediatR(cfg =>
            {
                cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
                cfg.AddOpenBehavior(typeof(RequestLoggingBehavior<,>));
            });
            return services;
        }
    }
}