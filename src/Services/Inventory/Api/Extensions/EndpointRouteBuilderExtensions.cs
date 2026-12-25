namespace Vendora.Services.Inventory.Api.Extensions;

public static class EndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("api")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        api.MapInventoryItems();

        // For other services only. The Gateway has no route to it, so it asks for no token.
        var internalApi = app.MapGroup("internal")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        internalApi.MapInternalInventoryItems();
        
        return app;
    }
}