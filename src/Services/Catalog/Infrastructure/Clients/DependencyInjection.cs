namespace Vendora.Services.Catalog.Infrastructure.Clients;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddServiceClients(IConfiguration configuration)
        {
            services.AddInventoryServiceClient(configuration);
            services.AddImagingServiceClient(configuration);
            return services;
        }

        public IServiceCollection AddInventoryServiceClient(IConfiguration configuration)
        {
            services.AddHttpClient<IInventoryClient, HttpInventoryClient>(client =>
            {
                client.BaseAddress = new Uri(
                    configuration["Services:Inventory:BaseAddress"]
                    ?? throw new InvalidOperationException(
                        "Missing Services:Inventory:BaseAddress configuration."));

                client.Timeout = TimeSpan.FromSeconds(5);
            });

            return services;
        }

        public IServiceCollection AddImagingServiceClient(IConfiguration configuration)
        {
            services.AddHttpClient<IImageBackgroundRemover, HttpImageBackgroundRemover>(client =>
            {
                client.BaseAddress = new Uri(
                    configuration["Services:Imaging:BaseAddress"]
                    ?? throw new InvalidOperationException(
                        "Missing Services:Imaging:BaseAddress configuration."));

                // Imaging takes about three seconds for a phone photo and works on one image at a time,
                // so a few others can go first.
                client.Timeout = TimeSpan.FromSeconds(20);
            });

            return services;
        }
    }
}