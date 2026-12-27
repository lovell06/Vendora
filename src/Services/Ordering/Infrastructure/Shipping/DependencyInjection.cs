using Microsoft.Extensions.Options;

namespace Vendora.Services.Ordering.Infrastructure.Shipping;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddShippingFeePolicy()
        {
            services.AddOptions<ShippingOptions>()
                .BindConfiguration(ShippingOptions.SectionName)
                .Validate(
                    options => options is { FlatFee: >= 0, FreeThreshold: >= 0 },
                    "Shipping:FlatFee and Shipping:FreeThreshold must both be set, to 0 or more.");

            return services.AddSingleton(provider =>
            {
                var options = provider.GetRequiredService<IOptions<ShippingOptions>>().Value;

                return new ShippingFeePolicy(options.FlatFee!.Value, options.FreeThreshold!.Value);
            });
        }
    }
}
