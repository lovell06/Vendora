using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.Show;

public sealed class ShowProductRequest
{
    public const string Pattern = "/show/{id}";

    public long Id { get; init; }

    public ShowProduct.Command ToCommand()
    {
        return new ShowProduct.Command(Id);
    }
}