namespace Vendora.Services.Catalog.Api.Products.AddImageCutout;

public static class AddProductImageCutoutEndpoint
{
    public static void MapAddProductImageCutoutEndpoint(this RouteGroupBuilder group)
    {
        group.MapPost(AddProductImageCutoutRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        [AsParameters] AddProductImageCutoutRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand();

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.NoContent();
    }
}
