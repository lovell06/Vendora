using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Npgsql;

namespace Vendora.Services.Catalog.Api.ExceptionHandlers;

public sealed class ConflictExceptionHandler(ILogger<ConflictExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var error = exception switch
        {
            DbUpdateConcurrencyException => Error.Conflict(
                code: "catalog.concurrency_conflict",
                message: "The resource was modified by another request. Please retry again."),

            DbUpdateException
            {
                InnerException: PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation
                }
            } => Error.Conflict(
                code: "catalog.duplicate",
                message: "A record with same unique value already exists."),

            _ => null
        };

        if (error is null)
            return false;
        
        logger.LogWarning(
            "{Method} {Path} returned 409 {ErrorCode}: {Reason} (TraceId {TraceId})",
            httpContext.Request.Method, httpContext.Request.Path, error.Code,
            (exception.InnerException as PostgresException)?.MessageText ?? exception.Message,
            Activity.Current?.Id ?? httpContext.TraceIdentifier);

        await error.ToHttpResult().ExecuteAsync(httpContext);

        return true;
    }
}