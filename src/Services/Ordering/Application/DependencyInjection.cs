using Vendora.Services.Ordering.Application.Orders;

namespace Vendora.Services.Ordering.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApplicationLayer()
        {
            return services
                .AddMediatRHandlers()
                .AddScoped<CartPricer>()
                .AddTimeProvider();
        }
        
        internal IServiceCollection AddMediatRHandlers()
        {        
            services.AddMediatR(config =>
            {
                config.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
                config.AddOpenBehavior(typeof(RequestLoggingBehavior<,>));
            });

            return services;
        }

        internal IServiceCollection AddTimeProvider()
        {
            return services.AddSingleton(TimeProvider.System);
        }
    }
}
