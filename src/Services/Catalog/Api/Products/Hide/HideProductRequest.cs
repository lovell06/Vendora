using Vendora.Services.Catalog.Application.Products;

namespace Vendora.Services.Catalog.Api.Products.Hide;

public sealed class HideProductRequest
{
    public const string Pattern = "/hide/{id}";

    public long Id { get; init; }

    public HideProduct.Command ToCommand()
    {
        return new HideProduct.Command(Id);
    }
}