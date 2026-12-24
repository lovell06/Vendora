using Microsoft.AspNetCore.Mvc;

namespace Vendora.Services.Catalog.Api.Products.AddImages;

public static class AddProductImagesEndpoint
{
    public static void MapAddProductImagesEndpoint(this RouteGroupBuilder group)
    {
        group.MapPost(AddProductImagesRequest.Pattern, Handle)
            .RequireAuthorization(AuthorizationPolicies.ManageProducts)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ProductImageLimits.MaxRequestBytes));
    }

    private static async Task<IResult> Handle(
        long id,
        [FromForm] AddProductImagesRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var cmd = request.ToCommand(id);

        var result = await sender.Send(cmd, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        return TypedResults.Created($"/api/products/{id}", new { imageIds = result.Value.ImageIds });
    }
}
