namespace Vendora.Services.Catalog.Api.Products.ChangeImageDisplay;

public static class ChangeProductImageDisplayEndpoint
{
    public static void MapChangeProductImageDisplayEndpoint(this RouteGroupBuilder group)
    {
        group.MapPut(ChangeProductImageDisplayRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts);
    }

    private static async Task<IResult> Handle(
        long id,
        long imageId,
        ChangeProductImageDisplayRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand(id, imageId);

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.NoContent();
    }
}
