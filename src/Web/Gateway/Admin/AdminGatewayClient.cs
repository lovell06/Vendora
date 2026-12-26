using System.Globalization;
using System.Net;
using System.Net.Http.Headers;

namespace Vendora.Web.Gateway.Admin;

// Back-office calls to the Catalog and Inventory APIs through the Gateway. Categories are read anonymously; everything else sends the bearer token.
public sealed class AdminGatewayClient(GatewayTransport transport)
{
    public const string Currency = "VND";

    // ---- Categories ----

    public Task<ApiResult<CategoryListDto>> ListCategoriesAsync(int page = 1, int size = 100, CancellationToken ct = default) =>
        transport.SendAsync<CategoryListDto>(HttpMethod.Get, $"api/categories?page={page}&size={size}", ct: ct);

    public Task<ApiResult<CategoryDto>> GetCategoryAsync(int id, CancellationToken ct = default) =>
        transport.SendAsync<CategoryDto>(HttpMethod.Get, $"api/categories/{id}", ct: ct);

    public Task<ApiResult<NoContent>> CreateCategoryAsync(string name, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Post, "api/categories/create", new { name }, auth: true, ct: ct);

    public Task<ApiResult<NoContent>> UpdateCategoryAsync(int id, string name, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Put, "api/categories/update", new { id, name }, auth: true, ct: ct);

    public Task<ApiResult<NoContent>> DeleteCategoryAsync(int id, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Delete, $"api/categories/delete/{id}", auth: true, ct: ct);

    public Task<ApiResult<NoContent>> RestoreCategoryAsync(int id, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Patch, $"api/categories/restore/{id}", auth: true, ct: ct);

    // ---- Products ----

    // Without a state, every product that is not deleted is returned. States: visible, hidden, discontinued, deleted.
    public Task<ApiResult<ManagedProductListDto>> ListProductsAsync(
        int page, int size, int? categoryId = null, string? search = null, string? state = null, CancellationToken ct = default)
    {
        var url = $"api/products/manage?page={page}&size={size}";
        if (categoryId is not null) url += $"&categoryId={categoryId}";
        if (!string.IsNullOrWhiteSpace(search)) url += $"&search={Uri.EscapeDataString(search.Trim())}";
        if (!string.IsNullOrEmpty(state)) url += $"&state={state}";
        return transport.SendAsync<ManagedProductListDto>(HttpMethod.Get, url, auth: true, ct: ct);
    }

    public async Task<ApiResult<ManagedProductDto>> GetProductAsync(long id, CancellationToken ct = default)
    {
        var result = await transport.SendAsync<ManagedProductResponse>(HttpMethod.Get, $"api/products/manage/{id}", auth: true, ct: ct);
        return result.Ok && result.Value is not null
            ? ApiResult<ManagedProductDto>.Success(result.Value.Product, result.Status)
            : ApiResult<ManagedProductDto>.Fail(result.Error ?? Localization.Text.Get("Could not load the product."), result.Status, result.Code);
    }

    public async Task<ApiResult<long>> CreateProductAsync(CreateProductInput input, CancellationToken ct = default)
    {
        var inv = CultureInfo.InvariantCulture;
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(input.Name), "Name");
        form.Add(new StringContent(input.Description ?? ""), "Description");
        form.Add(new StringContent(input.Brand), "Brand");
        form.Add(new StringContent(input.CategoryId.ToString(inv)), "CategoryId");
        form.Add(new StringContent(Currency), "Currency");
        form.Add(new StringContent(input.IsVisible ? "true" : "false"), "IsVisible");

        for (var i = 0; i < input.Variants.Count; i++)
        {
            var v = input.Variants[i];
            form.Add(new StringContent(v.Sku), $"ProductVariants[{i}].Sku");
            form.Add(new StringContent(v.Name), $"ProductVariants[{i}].Name");
            form.Add(new StringContent(v.Price.ToString(inv)), $"ProductVariants[{i}].Price");
            for (var j = 0; j < v.ImageIndexes.Count; j++)
                form.Add(new StringContent(v.ImageIndexes[j].ToString(inv)), $"ProductVariants[{i}].ImageIndexes[{j}]");
        }

        AddImages(form, input.Images);

        var result = await transport.SendFormAsync<CreatedProductDto>(HttpMethod.Post, "api/products/create", form, ct: ct);
        return result.Ok && result.Value is not null
            ? ApiResult<long>.Success(result.Value.Id, result.Status)
            : ApiResult<long>.Fail(result.Error ?? Localization.Text.Get("The action failed."), result.Status, result.Code);
    }

    // The form owns the streams and closes them when it is disposed.
    private static void AddImages(MultipartFormDataContent form, IReadOnlyList<ProductImageFile> images)
    {
        for (var i = 0; i < images.Count; i++)
        {
            var image = images[i];
            var index = i.ToString(CultureInfo.InvariantCulture);
            AddOriginal(form, "Images", image);
            if (image.Cutout is { } bytes)
            {
                var part = new ByteArrayContent(bytes);
                part.Headers.ContentType = new MediaTypeHeaderValue("image/webp");
                form.Add(part, "Cutouts", $"cutout-{index}.webp");
                form.Add(new StringContent(index), "CutoutImageIndexes");
            }
            if (image.UseCutout) form.Add(new StringContent(index), "DisplayCutoutIndexes");
        }
    }

    private static void AddOriginal(MultipartFormDataContent form, string field, ProductImageFile image)
    {
        var part = new StreamContent(image.OpenRead());
        part.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
        form.Add(part, field, image.FileName);
    }

    public Task<ApiResult<NoContent>> UpdateProductAsync(
        long id, string name, string? description, string brand, int categoryId, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Put, "api/products/update",
            new { id, name, description, brand, categoryId }, auth: true, ct: ct);

    public Task<ApiResult<NoContent>> DiscontinueProductAsync(long id, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Patch, $"api/products/discontinue/{id}", auth: true, ct: ct);

    public Task<ApiResult<NoContent>> ReactivateProductAsync(long id, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Patch, $"api/products/reactivate/{id}", auth: true, ct: ct);

    public Task<ApiResult<NoContent>> DeleteProductAsync(long id, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Delete, $"api/products/delete/{id}", auth: true, ct: ct);

    public Task<ApiResult<NoContent>> RestoreProductAsync(long id, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Patch, $"api/products/restore/{id}", auth: true, ct: ct);

    public Task<ApiResult<NoContent>> HideProductAsync(long id, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Patch, $"api/products/hide/{id}", auth: true, ct: ct);

    public Task<ApiResult<NoContent>> ShowProductAsync(long id, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Patch, $"api/products/show/{id}", auth: true, ct: ct);

    // ---- Variants. The SKU cannot change after the variant is created. ----

    public Task<ApiResult<NoContent>> AddVariantAsync(
        long productId, string sku, string name, decimal price, IReadOnlyList<long> imageIds, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Post, $"api/products/{productId}/variants",
            new { sku, name, price, imageIds }, auth: true, ct: ct);

    public Task<ApiResult<NoContent>> UpdateVariantAsync(
        long productId, long variantId, string name, decimal price, IReadOnlyList<long> imageIds, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Put, $"api/products/{productId}/variants/{variantId}",
            new { name, price, imageIds }, auth: true, ct: ct);

    public Task<ApiResult<NoContent>> RemoveVariantAsync(long productId, long variantId, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Delete, $"api/products/{productId}/variants/{variantId}", auth: true, ct: ct);

    // ---- Images ----

    public async Task<ApiResult<byte[]>> PreviewCutoutAsync(ProductImageFile image, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        AddOriginal(form, "image", image);
        return await transport.SendFormForBytesAsync(HttpMethod.Post, "api/products/images/cutout", form, ct);
    }

    public Task<ApiResult<NoContent>> AddCutoutAsync(long productId, long imageId, CancellationToken ct) =>
        transport.SendAsync<NoContent>(HttpMethod.Post, $"api/products/{productId}/images/{imageId}/cutout", auth: true, ct: ct);

    public Task<ApiResult<NoContent>> SetImageDisplayAsync(long productId, long imageId, bool useCutout, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Put, $"api/products/{productId}/images/{imageId}/display", new { useCutout }, auth: true, ct: ct);

    public async Task<ApiResult<AddedImagesDto>> AddImagesAsync(long productId, IReadOnlyList<ProductImageFile> images, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        AddImages(form, images);
        return await transport.SendFormAsync<AddedImagesDto>(HttpMethod.Post, $"api/products/{productId}/images", form, ct: ct);
    }

    // orderedImageIds must name every image of the product. The first one becomes the main image.
    public Task<ApiResult<NoContent>> ArrangeImagesAsync(long productId, IReadOnlyList<long> orderedImageIds, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Put, $"api/products/{productId}/images",
            new { orderedImageIds, primaryImageId = orderedImageIds[0] }, auth: true, ct: ct);

    public Task<ApiResult<NoContent>> RemoveImageAsync(long productId, long imageId, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Delete, $"api/products/{productId}/images/{imageId}", auth: true, ct: ct);

    // ---- Stock ----

    // sku matches any part of the SKU. maxAvailable keeps the items that can sell at most that many.
    public Task<ApiResult<InventoryListDto>> ListStockAsync(
        int page, int size, string? sku = null, int? maxAvailable = null, CancellationToken ct = default)
    {
        var url = $"api/inventory-items?page={page}&size={size}";
        if (!string.IsNullOrWhiteSpace(sku)) url += $"&sku={Uri.EscapeDataString(sku.Trim())}";
        if (maxAvailable is not null) url += $"&maxAvailable={maxAvailable}";
        return transport.SendAsync<InventoryListDto>(HttpMethod.Get, url, auth: true, ct: ct);
    }

    // NotFound means that Inventory has no item for this variant yet: it creates one when the event about the new variant arrives.
    public async Task<ApiResult<InventoryItemDto>> FindStockAsync(long variantId, string sku, CancellationToken ct = default)
    {
        var result = await ListStockAsync(1, 100, sku, ct: ct);
        if (!result.Ok || result.Value is null) return ApiResult<InventoryItemDto>.Fail(result.Error ?? "", result.Status, result.Code);
        return result.Value.InventoryItems.FirstOrDefault(item => item.ProductVariantId == variantId) is { } found
            ? ApiResult<InventoryItemDto>.Success(found, result.Status)
            : ApiResult<InventoryItemDto>.Fail(Localization.Text.Get("The stock record is not ready yet."), HttpStatusCode.NotFound);
    }

    public Task<ApiResult<NoContent>> AdjustStockAsync(
        long inventoryItemId, int quantityChange, string reason, CancellationToken ct = default) =>
        transport.SendAsync<NoContent>(HttpMethod.Post, "api/inventory-items/adjust",
            new { inventoryItemId, quantityChange, reason }, auth: true, ct: ct);

    public Task<ApiResult<StockAdjustmentListDto>> ListStockAdjustmentsAsync(
        long variantId, int page, int size, CancellationToken ct = default) =>
        transport.SendAsync<StockAdjustmentListDto>(HttpMethod.Get,
            $"api/inventory-items/{variantId}/adjustments?page={page}&size={size}", auth: true, ct: ct);
}
