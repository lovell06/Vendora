namespace Vendora.Services.Identity.Worker.EventHandlers;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddIntegrationEventHandlers()
        {
            services.AddTransient<
                IIntegrationEventHandler<UserRegisteredEvent>, 
                SendVerificationEmailOnUserRegisteredHandler>();

            return services;
        }
    }
}