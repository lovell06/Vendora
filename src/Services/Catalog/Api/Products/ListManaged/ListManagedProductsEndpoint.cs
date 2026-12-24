namespace Vendora.Services.Catalog.Api.Products.ListManaged;

public static class ListManagedProductsEndpoint
{
    public static void MapListManagedProductsEndpoint(this RouteGroupBuilder group)
    {
        group.MapGet(ListManagedProductsRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        [AsParameters] ListManagedProductsRequest request,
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