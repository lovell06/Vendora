namespace Vendora.Services.Inventory.Infrastructure.Persistence;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddPersistenceServices(IConfiguration configuration)
        {
            return services
                .AddDbContextConnection(configuration)
                .AddUnitOfWorkServices();
        }

        private IServiceCollection AddDbContextConnection(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("Postgres")
                                   ?? throw new InvalidOperationException("Postgres connection string is not configured.");
            services.AddDbContext<ApplicationDbContext>(options =>
            {
                options.UseNpgsql(connectionString);
            });

            return services;
        }

        private IServiceCollection AddUnitOfWorkServices()
        {
            services.AddScoped<IUnitOfWork, EfCoreUnitOfWork>();
            return services;
        }
    }
}