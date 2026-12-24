namespace Vendora.Services.Catalog.Api.Products.RemoveImage;

public static class RemoveProductImageEndpoint
{
    public static void MapRemoveProductImageEndpoint(this RouteGroupBuilder group)
    {
        group.MapDelete(RemoveProductImageRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        [AsParameters] RemoveProductImageRequest request,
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
