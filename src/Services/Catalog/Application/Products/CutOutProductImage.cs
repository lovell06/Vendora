using Vendora.Services.Catalog.Application.Abstractions.Clients.Imaging;

namespace Vendora.Services.Catalog.Application.Products;

// Shows the admin what an image looks like without its background. Stores nothing.
public static class CutOutProductImage
{
    public sealed record Command(ProductImageUpload Image) : ICommand<Response>;

    // Cutout is null when the background of the image is transparent already.
    public sealed record Response(byte[]? Cutout);

    public sealed class Handler(IImageBackgroundRemover backgroundRemover) : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command cmd, CancellationToken cancellationToken)
        {
            var validationError = ProductImageFiles.Validate([cmd.Image], existingCount: 0);
            if (validationError is not null)
                return Result<Response>.Failure(validationError);

            var result = await backgroundRemover.RemoveAsync(cmd.Image, cancellationToken);

            return result.IsFailure
                ? Result<Response>.Failure(result.Error)
                : Result<Response>.Success(new Response(result.Value));
        }
    }
}
