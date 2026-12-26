using Vendora.Services.Identity.Application.Users;

namespace Vendora.Services.Identity.Infrastructure.Queries;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddQueryServices()
        {
            services.AddScoped<GetMyProfile.IQueryService, EfCoreGetMyProfileQueryService>();

            return services;
        }
    }
}
