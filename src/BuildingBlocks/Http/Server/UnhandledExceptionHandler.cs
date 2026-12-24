using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Vendora.BuildingBlocks.Results;

namespace Vendora.BuildingBlocks.Http;

public sealed class UnhandledExceptionHandler(ILogger<UnhandledExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        // The client disconnected: not a server error.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        // Malformed body, route or query. In Development minimal APIs throw this instead of returning 400.
        if (exception is BadHttpRequestException badRequest)
        {
            // No stack trace: it is always the framework's. For JSON, the inner exception names the field.
            logger.LogInformation("Bad request on {Method} {Path}: {Reason} (TraceId {TraceId})",
                httpContext.Request.Method, httpContext.Request.Path,
                (badRequest.InnerException as JsonException ?? (Exception)badRequest).Message, TraceId(httpContext));

            await TypedResults.Problem(statusCode: badRequest.StatusCode).ExecuteAsync(httpContext);
            return true;
        }

        logger.LogError(exception, "Unhandled exception on {Method} {Path} (TraceId {TraceId})",
            httpContext.Request.Method, httpContext.Request.Path,
            TraceId(httpContext));

        await Error.Unexpected(ProblemCodes.Unexpected, exception.Message)
            .ToHttpResult()
            .ExecuteAsync(httpContext);
        return true;
    }

    private static string TraceId(HttpContext httpContext) => Activity.Current?.Id ?? httpContext.TraceIdentifier;
}
