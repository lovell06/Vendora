using Vendora.Services.Catalog.Api.Products.AddImageCutout;
using Vendora.Services.Catalog.Api.Products.AddImages;
using Vendora.Services.Catalog.Api.Products.AddVariant;
using Vendora.Services.Catalog.Api.Products.ArrangeImages;
using Vendora.Services.Catalog.Api.Products.ChangeImageDisplay;
using Vendora.Services.Catalog.Api.Products.CutOutImage;
using Vendora.Services.Catalog.Api.Products.GetManaged;
using Vendora.Services.Catalog.Api.Products.GetVariant;
using Vendora.Services.Catalog.Api.Products.Hide;
using Vendora.Services.Catalog.Api.Products.ListManaged;
using Vendora.Services.Catalog.Api.Products.RemoveImage;
using Vendora.Services.Catalog.Api.Products.RemoveVariant;
using Vendora.Services.Catalog.Api.Products.Show;
using Vendora.Services.Catalog.Api.Products.UpdateVariant;

namespace Vendora.Services.Catalog.Api.Products;

public static class GroupMapper
{
    public static void MapProducts(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/products").WithTags("Products");

        group.MapCreateProductEndpoint();
        group.MapListProductEndpoint();
        group.MapGetProductEndpoint();
        group.MapUpdateProductEndpoint();
        group.MapDeleteProductEndpoint();
        group.MapRestoreProductEndpoint();
        group.MapDiscontinueProductEndpoint();
        group.MapReactivateProductEndpoint();
        group.MapListProductsByIdsEndpoint();
        group.MapGetProductVariantEndpoint();
        group.MapListManagedProductsEndpoint();
        group.MapGetManagedProductEndpoint();
        group.MapHideProductEndpoint();
        group.MapShowProductEndpoint();
        group.MapAddProductVariantEndpoint();
        group.MapUpdateProductVariantEndpoint();
        group.MapRemoveProductVariantEndpoint();
        group.MapAddProductImagesEndpoint();
        group.MapArrangeProductImagesEndpoint();
        group.MapRemoveProductImageEndpoint();
        group.MapCutOutProductImageEndpoint();
        group.MapAddProductImageCutoutEndpoint();
        group.MapChangeProductImageDisplayEndpoint();
    }
}