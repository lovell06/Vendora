using Vendora.Services.Catalog.Application.Abstractions.Storage;

namespace Vendora.Services.Catalog.Application.Products;

public record ProductImageUpload(Func<Stream> OpenReadStream, string ContentType, long SizeBytes);

// The cutouts that come with new images. Files[i] belongs to the image at ImageIndexes[i]. The store shows the
// images in DisplayIndexes without their background; one without a file here never had a background.
public sealed record ProductCutoutUploads(
    IReadOnlyList<ProductImageUpload> Files,
    IReadOnlyList<int> ImageIndexes,
    IReadOnlyList<int> DisplayIndexes);

// What creating a product and changing its images have in common.
public static class ProductImageFiles
{
    public const int MaxCount = 10;
    public const long MaxSizeBytes = 5 * 1024 * 1024;
    public const long MaxCutoutSizeBytes = 1024 * 1024;
    public const string CutoutContentType = "image/webp";
    public static readonly IReadOnlySet<string> AllowedContentTypes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "image/jpeg", "image/png", "image/webp" };

    // Returns null when the images can be added to a product that already has existingCount images.
    internal static Error? Validate(IReadOnlyList<ProductImageUpload> images, int existingCount)
    {
        if (images.Count == 0)
            return Error.Validation(
                code: "product_creation.images_empty",
                message: "At least one image is required.");

        if (existingCount + images.Count > MaxCount)
            return Error.Validation(
                code: "product_creation.too_many_images",
                message: $"A product can have at most {MaxCount} images.");

        for (var index = 0; index < images.Count; index++)
        {
            var image = images[index];

            if (!AllowedContentTypes.Contains(image.ContentType.Trim()))
                return Error.Validation(
                    code: "product_creation.image_type_not_allowed",
                    message: $"Image {index} has type '{image.ContentType}'. Allowed types: {string.Join(", ", AllowedContentTypes)}.");

            if (image.SizeBytes <= 0)
                return Error.Validation(
                    code: "product_creation.image_empty",
                    message: $"Image {index} is empty.");

            if (image.SizeBytes > MaxSizeBytes)
                return Error.Validation(
                    code: "product_creation.image_too_large",
                    message: $"Image {index} is larger than {MaxSizeBytes / (1024 * 1024)} MB.");
        }

        return null;
    }

    // Returns null when every cutout belongs to one of the images and is a file that Imaging can have made.
    internal static Error? ValidateCutouts(ProductCutoutUploads? cutouts, IReadOnlyList<ProductImageUpload> images)
    {
        if (cutouts is null)
            return null;

        if (cutouts.Files.Count != cutouts.ImageIndexes.Count)
            return Invalid("Every cutout needs the index of its image.");

        foreach (var indexes in new[] { cutouts.ImageIndexes, cutouts.DisplayIndexes })
        {
            if (indexes.Any(index => index < 0 || index >= images.Count))
                return Invalid($"Only image indexes 0 to {images.Count - 1} exist.");

            if (indexes.Distinct().Count() != indexes.Count)
                return Invalid("An image index is named more than once.");
        }

        foreach (var file in cutouts.Files)
        {
            if (!string.Equals(file.ContentType.Trim(), CutoutContentType, StringComparison.OrdinalIgnoreCase))
                return Invalid($"A cutout must have type {CutoutContentType}, not '{file.ContentType}'.");

            if (file.SizeBytes is <= 0 or > MaxCutoutSizeBytes)
                return Invalid($"A cutout must not be empty or larger than {MaxCutoutSizeBytes / (1024 * 1024)} MB.");
        }

        // A JPEG cannot be transparent, so showing one without its background needs a cutout.
        foreach (var index in cutouts.DisplayIndexes.Except(cutouts.ImageIndexes))
        {
            if (string.Equals(images[index].ContentType.Trim(), "image/jpeg", StringComparison.OrdinalIgnoreCase))
                return Invalid($"Image {index} is a JPEG and has no cutout to show.");
        }

        return null;

        static Error Invalid(string message) => Error.Validation("product_creation.cutout_invalid", message);
    }

    // Returns the cutout of the image that was just stored under objectKey, or null when it has none.
    // The key of a new file is added to storedKeys.
    internal static async Task<(string ObjectKey, long SizeBytes)?> StoreCutoutAsync(
        IObjectStorage objectStorage,
        ProductCutoutUploads? cutouts,
        int imageIndex,
        ProductImageUpload image,
        string objectKey,
        string prefix,
        List<string> storedKeys,
        CancellationToken ct)
    {
        if (cutouts is null)
            return null;

        for (var i = 0; i < cutouts.Files.Count; i++)
        {
            if (cutouts.ImageIndexes[i] != imageIndex)
                continue;

            await using var content = cutouts.Files[i].OpenReadStream();

            var cutoutKey = await objectStorage.StoreAsync(content, CutoutContentType, prefix, ct);
            storedKeys.Add(cutoutKey);

            return (cutoutKey, cutouts.Files[i].SizeBytes);
        }

        return cutouts.DisplayIndexes.Contains(imageIndex) ? (objectKey, image.SizeBytes) : null;
    }

    // Never throws: a file that stays behind is only wasted space. The request may already be
    // cancelled, so the cleanup has its own time limit.
    internal static async Task DeleteAsync(
        IObjectStorage objectStorage,
        IReadOnlyCollection<string> objectKeys,
        ILogger logger)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        foreach (var key in objectKeys)
        {
            try
            {
                await objectStorage.DeleteIfExistsAsync(key, timeout.Token);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not delete unused product image {ObjectKey}. It stays in storage.", key);
            }
        }
    }
}
