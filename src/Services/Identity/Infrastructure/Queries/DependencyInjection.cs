using Vendora.Services.Identity.Application.Addresses;
using Vendora.Services.Identity.Application.Users;

namespace Vendora.Services.Identity.Infrastructure.Queries;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddQueryServices()
        {
            services.AddScoped<GetMyProfile.IQueryService, EfCoreGetMyProfileQueryService>();
            services.AddScoped<ListAddresses.IQueryService, EfCoreListAddressesQueryService>();
            services.AddScoped<GetAddress.IQueryService, EfCoreGetAddressQueryService>();

            return services;
        }
    }
}
