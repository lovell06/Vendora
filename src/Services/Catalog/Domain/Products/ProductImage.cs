using Vendora.BuildingBlocks.Results;

namespace Vendora.Services.Catalog.Domain.Products;

public class ProductImage
{
    public long Id { get; init; }
    public required long ProductId { get; init; }
    public string ObjectKey { get; init; } = null!;
    public string ContentType { get; init; } = null!;
    public long SizeBytes { get; init; }
    public bool IsPrimary { get; private set; }
    public int SortOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; init; }

    // The image without its background. The same file as ObjectKey when the image never had a background.
    public string? CutoutObjectKey { get; private set; }
    public long? CutoutSizeBytes { get; private set; }

    // Whether the store shows the cutout instead of the original.
    public bool UseCutout { get; private set; }

    // Every file of the image, each named once.
    public IReadOnlyList<string> ObjectKeys =>
        CutoutObjectKey is null || CutoutObjectKey == ObjectKey ? [ObjectKey] : [ObjectKey, CutoutObjectKey];

    public Product? Product { get; init; }

    private ProductImage()
    {
    }

    public static Result<ProductImage> Create(
        long productId,
        string objectKey,
        string contentType,
        long sizeBytes,
        bool isPrimary,
        int sortedOrder,
        DateTimeOffset creationDate,
        string? cutoutObjectKey = null,
        long? cutoutSizeBytes = null,
        bool useCutout = false)
    {
        if (productId < 0)
            return Result<ProductImage>.Failure(Errors.InvalidProductId);

        objectKey = objectKey.Trim();
        contentType = contentType.Trim();
        
        if (string.IsNullOrEmpty(objectKey))
            return Result<ProductImage>.Failure(Errors.ProductImageObjectKeyEmpty);
        
        if (string.IsNullOrEmpty(contentType))
            return Result<ProductImage>.Failure(Errors.ProductImageContentTypeEmpty);
        
        if (sortedOrder < 1)
            return Result<ProductImage>.Failure(Errors.InvalidProductImageIndex);
        
        var image = new ProductImage
        {
            Id = 0,
            ProductId = productId,
            ObjectKey = objectKey,
            ContentType = contentType,
            IsPrimary = isPrimary,
            SizeBytes = sizeBytes,
            SortOrder = sortedOrder,
            CreatedAt = creationDate
        };

        if (cutoutObjectKey is not null)
            image.SetCutout(cutoutObjectKey, cutoutSizeBytes ?? 0);

        var showResult = image.ShowCutout(useCutout);

        return showResult.IsFailure
            ? Result<ProductImage>.Failure(showResult.Error)
            : Result<ProductImage>.Success(image);
    }

    internal void SetCutout(string objectKey, long sizeBytes)
    {
        CutoutObjectKey = objectKey;
        CutoutSizeBytes = sizeBytes;
    }

    internal Result ShowCutout(bool useCutout)
    {
        if (useCutout && CutoutObjectKey is null)
            return Result.Failure(Errors.ProductImageCutoutMissing);

        UseCutout = useCutout;
        return Result.Success();
    }

    internal Result SetPrimary()
    {
        if (IsPrimary)
            return Result.Success();

        IsPrimary = true;
        return Result.Success();
    }

    internal Result UnsetPrimary()
    {
        if (!IsPrimary)
            return Result.Success();

        IsPrimary = false;
        return Result.Success();
    }

    internal Result ChangeSortOrder(int sortedOrder)
    {
        if (sortedOrder < 1)
            return Result.Failure(Errors.InvalidProductImageIndex);
            
        if (SortOrder == sortedOrder)
            return Result.Success();

        SortOrder = sortedOrder;
        return Result.Success();
    }
}