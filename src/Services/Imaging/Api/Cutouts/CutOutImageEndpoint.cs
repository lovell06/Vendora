using System.Diagnostics;
using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Imaging.Api.Cutouts;

public static class CutOutImageEndpoint
{
    public const string OneAtATime = "one-cutout-at-a-time";

    // The body is the image file itself. 200: the cutout as WebP. 204: the background is transparent already.
    public static void MapCutOutImageEndpoint(this RouteGroupBuilder group)
    {
        group.MapPost("/images/cutout", Handle)
            .RequireRateLimiting(OneAtATime);
    }

    private static async Task<IResult> Handle(
        HttpRequest request,
        BackgroundRemover remover,
        ILogger<BackgroundRemover> logger,
        CancellationToken cancellationToken)
    {
        using var file = new MemoryStream();
        await request.Body.CopyToAsync(file, cancellationToken);

        var started = Stopwatch.GetTimestamp();

        var result = remover.Remove(file.ToArray(), cancellationToken);

        if (result.IsFailure)
            return result.Error.ToHttpResult();

        if (result.Value is not { } cutout)
            return TypedResults.NoContent();

        logger.LogInformation("Background removed in {ElapsedMs} ms: {InputBytes} bytes in, {OutputBytes} bytes out.",
            (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds, file.Length, cutout.Length);

        return TypedResults.Bytes(cutout, "image/webp");
    }
}
