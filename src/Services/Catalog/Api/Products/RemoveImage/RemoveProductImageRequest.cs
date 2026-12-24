using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.RemoveImage;

public sealed class RemoveProductImageRequest
{
    public const string Pattern = "/{id:long}/images/{imageId:long}";

    public long Id { get; init; }
    public long ImageId { get; init; }

    public RemoveProductImage.Command ToCommand()
    {
        return new RemoveProductImage.Command(Id, ImageId);
    }
}
