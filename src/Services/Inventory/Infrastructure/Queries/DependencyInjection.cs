namespace Vendora.Services.Inventory.Infrastructure.Queries;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddQueryServices()
        {
            services.AddScoped<GetInventoryItem.IQueryService, EfCoreGetInventoryItemQueryService>();
            services.AddScoped<ListInventoryItems.IQueryService, EfCoreListInventoryItemsQueryService>();
            services.AddScoped<CheckInventoryAvailability.IQueryService, EfCoreCheckAvailabilityQueryService>();
            services.AddScoped<ListInventoryAdjustments.IQueryService, EfCoreListInventoryAdjustmentsQueryService>();
            services.AddScoped<ListAvailability.IQueryService, EfCoreListAvailabilityQueryService>();
        
            return services;
        }
    }
}