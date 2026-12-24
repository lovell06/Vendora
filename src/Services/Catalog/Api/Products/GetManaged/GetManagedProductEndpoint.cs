namespace Vendora.Services.Catalog.Api.Products.GetManaged;

public static class GetManagedProductEndpoint
{
    public static void MapGetManagedProductEndpoint(this RouteGroupBuilder group)
    {
        group.MapGet(GetManagedProductRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        [AsParameters] GetManagedProductRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var query = request.ToQuery();

        var result = await sender.Send(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.Ok(result.Value);
    }
}