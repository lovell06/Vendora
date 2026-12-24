namespace Vendora.Services.Catalog.Api.Products.UpdateVariant;

public static class UpdateProductVariantEndpoint
{
    public static void MapUpdateProductVariantEndpoint(this RouteGroupBuilder group)
    {
        group.MapPut(UpdateProductVariantRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        long id,
        long variantId,
        UpdateProductVariantRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand(id, variantId);

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.NoContent();
    }
}
