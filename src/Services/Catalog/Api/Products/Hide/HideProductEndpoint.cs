namespace Vendora.Services.Catalog.Api.Products.Hide;

public static class HideProductEndpoint
{
    public static void MapHideProductEndpoint(this RouteGroupBuilder group)
    {
        group.MapPatch(HideProductRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        [AsParameters] HideProductRequest request,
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