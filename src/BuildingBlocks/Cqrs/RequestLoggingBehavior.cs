using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Vendora.BuildingBlocks.Cqrs;

// The single place that logs a failed use case, so handlers only log what the error code does not say.
public sealed class RequestLoggingBehavior<TRequest, TResponse>(
    ILogger<RequestLoggingBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : IResultBase
{
    // Requests are nested in their use case: CreateProduct.Command is logged as CreateProduct.
    private static readonly string UseCase = typeof(TRequest).DeclaringType?.Name ?? typeof(TRequest).Name;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var response = await next(cancellationToken);

        if (!response.IsFailure)
            return response;

        var error = response.Error;
        var code = string.IsNullOrWhiteSpace(error.Code) ? "(no code)" : error.Code;
        var traceId = Activity.Current?.Id ?? "none";

        if (error.Type is ErrorType.Unexpected or ErrorType.Unavailable)
        {
            logger.LogError("{UseCase} failed: {ErrorCode}. {ErrorMessage} (TraceId {TraceId})",
                UseCase, code, error.Message, traceId);
            return response;
        }

        // A rejected read, such as an unknown product ID, is everyday traffic.
        var level = request is IQueryBase ? LogLevel.Debug : LogLevel.Information;

        logger.Log(level, "{UseCase} rejected: {ErrorType} {ErrorCode} (TraceId {TraceId})",
            UseCase, error.Type, code, traceId);

        return response;
    }
}
