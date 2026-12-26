using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.AddImageCutout;

public sealed class AddProductImageCutoutRequest
{
    public const string Pattern = "/{id:long}/images/{imageId:long}/cutout";

    public long Id { get; init; }
    public long ImageId { get; init; }

    public AddProductImageCutout.Command ToCommand()
    {
        return new AddProductImageCutout.Command(Id, ImageId);
    }
}
