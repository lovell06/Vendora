using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Vendora.BuildingBlocks.Http;
using Vendora.Services.Imaging.Api.Cutouts;

namespace Vendora.Services.Imaging.Api;

public static class DependencyInjection
{
    // Everything except the ISubjectModel, which needs a file of 179 MB.
    public static IServiceCollection AddApiLayer(this IServiceCollection services)
    {
        services.AddVendoraProblemDetails();
        services.AddExceptionHandler<UnhandledExceptionHandler>();
        services.AddHealthChecks();

        services.AddSingleton<BackgroundRemover>();

        // One image needs about 1 GB of memory, so the others wait. Their files are read when it is their turn.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status503ServiceUnavailable;
            options.AddConcurrencyLimiter(CutOutImageEndpoint.OneAtATime, limiter =>
            {
                limiter.PermitLimit = 1;
                limiter.QueueLimit = 10;
                limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            });
        });

        return services;
    }

    // For other services only. The Gateway has no route to it, so it asks for no token.
    public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("internal").MapCutOutImageEndpoint();

        return app;
    }
}
