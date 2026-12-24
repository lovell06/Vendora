namespace Vendora.Services.Cart.Application;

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

        public IServiceCollection AddMediatRHandlers()
        {
            services.AddMediatR(config =>
            {
                config.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
                config.AddOpenBehavior(typeof(RequestLoggingBehavior<,>));
            });
            return services;
        }

        public IServiceCollection AddTimeProvider()
        {
            services.AddSingleton(TimeProvider.System);

            return services;
        }
    }
}