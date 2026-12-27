using Vendora.Services.Identity.Api.Addresses;
using Vendora.Services.Identity.Api.Users;

namespace Vendora.Services.Identity.Api.Extensions;

public static class EndpointRouteBuilderExtension
{
    public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        api.MapAuth();
        api.MapUserEndpoints();
        api.MapAddressEndpoints();

        return app;
    }
}