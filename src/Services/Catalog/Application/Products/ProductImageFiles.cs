using Vendora.Services.Catalog.Application.Abstractions.Storage;

namespace Vendora.Services.Catalog.Application.Products;

public record ProductImageUpload(Func<Stream> OpenReadStream, string ContentType, long SizeBytes);

// What creating a product and changing its images have in common.
public static class ProductImageFiles
{
    public const int MaxCount = 10;
    public const long MaxSizeBytes = 5 * 1024 * 1024;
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
