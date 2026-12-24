namespace Vendora.Services.Catalog.Api.Products.AddVariant;

public static class AddProductVariantEndpoint
{
    public static void MapAddProductVariantEndpoint(this RouteGroupBuilder group)
    {
        group.MapPost(AddProductVariantRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        long id,
        AddProductVariantRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand(id);

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        var variantId = result.Value.VariantId;

        return TypedResults.Created($"/api/products/variants/{variantId}", new { id = variantId });
    }
}
