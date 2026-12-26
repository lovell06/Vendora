using System.Net.Http.Headers;
using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Catalog.Infrastructure.Clients;

public sealed class HttpImageBackgroundRemover(HttpClient client) : IImageBackgroundRemover
{
    public async Task<Result<byte[]?>> RemoveAsync(ProductImageUpload image, CancellationToken cancellationToken)
    {
        await using var file = image.OpenReadStream();

        using var content = new StreamContent(file);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(image.ContentType);

        try
        {
            using var response = await client.PostAsync("/internal/images/cutout", content, cancellationToken);

            return response.StatusCode switch
            {
                HttpStatusCode.OK =>
                    Result<byte[]?>.Success(await response.Content.ReadAsByteArrayAsync(cancellationToken)),
                HttpStatusCode.NoContent =>
                    Result<byte[]?>.Success(null),
                HttpStatusCode.BadRequest =>
                    Result<byte[]?>.Failure(await response.ReadErrorAsync(cancellationToken)),
                _ => Unavailable($"Imaging answered {(int)response.StatusCode}.")
            };
        }
        catch (HttpRequestException ex)
        {
            return Unavailable(ex.Message);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Unavailable($"Imaging did not answer within {client.Timeout.TotalSeconds} seconds.");
        }
    }

    private static Result<byte[]?> Unavailable(string reason) =>
        Result<byte[]?>.Failure(Error.Unavailable("product_image.cutout_unavailable", reason));
}
