namespace Vendora.Services.Ordering.Infrastructure.Authentication;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddAuthenticationServices()
        {
            return services
                .AddCurrentUserService();
        }
        
        private IServiceCollection AddCurrentUserService()
        {
            services.AddHttpContextAccessor();
            return services.AddScoped<ICurrentUser, CurrentUser>();
        }
    }
}