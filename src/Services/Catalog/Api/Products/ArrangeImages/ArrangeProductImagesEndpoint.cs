namespace Vendora.Services.Catalog.Api.Products.ArrangeImages;

public static class ArrangeProductImagesEndpoint
{
    public static void MapArrangeProductImagesEndpoint(this RouteGroupBuilder group)
    {
        group.MapPut(ArrangeProductImagesRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        long id,
        ArrangeProductImagesRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand(id);

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.NoContent();
    }
}
