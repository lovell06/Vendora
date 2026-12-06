using Vendora.BuildingBlocks.Messaging.EfCore;

namespace Vendora.Services.Ordering.Infrastructure.Persistence;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddPersistenceServices(IConfiguration configuration)
        {
            services
                .AddIntegrationEventOutbox<ApplicationDbContext>();

            return services
                .AddDbContextConnection(configuration)
                .AddUnitOfWorkServices();
        }

        private IServiceCollection AddDbContextConnection(IConfiguration configuration)
        {
            services.AddDbContext<ApplicationDbContext>(options =>
            {
                var conn = configuration.GetConnectionString("Postgres")
                           ?? throw new InvalidOperationException("Postgres connection string is not configured.");

                options.UseNpgsql(conn);
            });

            return services;
        }

        private IServiceCollection AddUnitOfWorkServices()
        {
            return services.AddScoped<IUnitOfWork, EfCoreUnitOfWork>();
        }
    }
}
