namespace Vendora.Services.Inventory.Infrastructure.Repositories;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddRepositoryServices()
        {
            services.AddScoped<IInventoryItemRepository, EfCoreInventoryItemRepository>();
            services.AddScoped<IStockReservationRepository, EfCoreStockReservationRepository>();
        
            return services;
        }
    }
}
