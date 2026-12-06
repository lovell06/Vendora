namespace Vendora.Services.Ordering.Infrastructure.Repositories;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddRepositoryServices()
        {
            services.AddScoped<IOrderRepository, EfCoreOrderRepository>();

            return services;
        }
    }
}