using Microsoft.AspNetCore.Mvc;

namespace Vendora.Services.Catalog.Api.Products.CutOutImage;

public static class CutOutProductImageEndpoint
{
    // 200: the image without its background, as WebP. 204: the background is transparent already.
    public static void MapCutOutProductImageEndpoint(this RouteGroupBuilder group)
    {
        group.MapPost(CutOutProductImageRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ProductImageLimits.MaxSingleImageRequestBytes));
    }

    private static async Task<IResult> Handle(
        [AsParameters] CutOutProductImageRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand();

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return result.Value.Cutout is { } cutout
            ? TypedResults.Bytes(cutout, "image/webp")
            : TypedResults.NoContent();
    }
}
