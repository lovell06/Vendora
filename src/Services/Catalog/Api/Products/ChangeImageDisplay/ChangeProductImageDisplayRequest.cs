using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.ChangeImageDisplay;

public sealed class ChangeProductImageDisplayRequest
{
    public const string Pattern = "/{id:long}/images/{imageId:long}/display";

    public required bool UseCutout { get; init; }

    public ChangeProductImageDisplay.Command ToCommand(long productId, long imageId)
    {
        return new ChangeProductImageDisplay.Command(productId, imageId, UseCutout);
    }
}
