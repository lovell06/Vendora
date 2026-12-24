namespace Vendora.Services.Catalog.Api.Products.Show;

public static class ShowProductEndpoint
{
    public static void MapShowProductEndpoint(this RouteGroupBuilder group)
    {
        group.MapPatch(ShowProductRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        [AsParameters] ShowProductRequest request,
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