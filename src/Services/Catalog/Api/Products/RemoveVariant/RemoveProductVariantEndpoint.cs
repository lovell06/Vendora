namespace Vendora.Services.Catalog.Api.Products.RemoveVariant;

public static class RemoveProductVariantEndpoint
{
    public static void MapRemoveProductVariantEndpoint(this RouteGroupBuilder group)
    {
        group.MapDelete(RemoveProductVariantRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        [AsParameters] RemoveProductVariantRequest request,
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
