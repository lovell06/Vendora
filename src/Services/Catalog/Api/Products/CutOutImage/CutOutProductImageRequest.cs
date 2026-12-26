using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.CutOutImage;

public sealed class CutOutProductImageRequest
{
    public const string Pattern = "/images/cutout";

    public required IFormFile Image { get; init; }

    public CutOutProductImage.Command ToCommand()
    {
        return new CutOutProductImage.Command(
            new ProductImageUpload(Image.OpenReadStream, Image.ContentType, Image.Length));
    }
}
